// The phone board: shows what is pinned on the PC and pins photos and text
// onto it. This file holds the page's state and talks to the PC; board.js,
// loaded after it, draws. Talks only to the Tack that served it (its phone
// server's routes):
//   GET  /api/board       200 the board (kept first, then newest), 304 if unchanged
//                         403 {state: "waiting", code} | {state: "denied" | "busy"}
//                         anything else: the PC can't be reached
//   GET  /api/events      a stream (Server-Sent Events) saying "change" whenever the
//                         board, or the answer this phone waits for, may have changed,
//                         and "bye" when a newer page took its place;
//                         403 unless this phone is allowed or waiting for an answer
//   POST /api/ask         ask the PC again after a denial
//   GET  /api/thumb/<id>, /api/print/<id>  a print's pictures (addressed by content, so cached)
//   GET  /api/file/<id>   a pinned file itself, as a download (never a folder)
//   POST /api/pin         a JPEG or PNG, or text/plain
// Every call but the stream carries X-Tack: 1, which tells the PC it comes from
// this page (EventSource adds no headers, so the stream never asks the PC anything).
"use strict";

const $ = (id) => document.getElementById(id);

// The longest side a photo is sent at. Phone cameras take 4000+ px; this
// keeps a send quick on a relayed link and is still sharp on a PC screen.
const MAX_SIDE = 2560;
// The states in which the PC may yet tell this page something: the stream stays
// open in them, and the browser opens it again by itself after a drop.
const LISTENING = ["ready", "waiting", "down"];
// After the PC turns the stream away, it opens again no sooner than this, so
// the board and the stream can never disagree in a tight loop.
const REOPEN_MS = 2000;
// A request with no answer by then counts as unreachable (a dead tunnel
// often just hangs); a photo upload gets longer.
const GET_TIMEOUT_MS = 6000;
const SEND_TIMEOUT_MS = 90000;

// loading | ready | waiting | denied | busy | down ("down" is the unreachable card).
let mode = "loading";
let pc = "";
let you = "";
let code = ""; // shown while waiting, to match the one on the PC
let etag = ""; // the board last drawn, so an unchanged one costs nothing
let prints = [];
let turn = 0; // which refresh is the latest; older answers are dropped
let source = null; // the stream of changes, while the page is in view
let bowedOut = false; // a newer page took the stream's place: wait to be looked at again
let reopen = 0; // the stream waiting out REOPEN_MS after it was turned away

// localStorage is optional (private windows, blocked storage): never throw.
function keep(key, value) {
  try {
    if (value === undefined) return localStorage.getItem(key);
    localStorage.setItem(key, value);
  } catch {}
  return null;
}

// Builds an element: h("p", {class: "x"}, "text", child...). Text only, never HTML.
function h(tag, props, ...kids) {
  const el = document.createElement(tag);
  for (const [name, value] of Object.entries(props || {})) {
    if (name.startsWith("on")) el.addEventListener(name.slice(2), value);
    else el.setAttribute(name, value);
  }
  el.append(...kids.filter((kid) => kid != null));
  return el;
}

// A request that gives up after `ms`. Resolves to {status, text, etag};
// rejects when there is no answer at all.
async function request(url, init, ms) {
  const abort = new AbortController();
  const stop = setTimeout(() => abort.abort(), ms);
  const headers = { "X-Tack": "1", ...(init.headers || {}) };
  try {
    const response = await fetch(url, { cache: "no-store", ...init, headers, signal: abort.signal });
    return { status: response.status, text: await response.text(), etag: response.headers.get("ETag") || "" };
  } finally {
    clearTimeout(stop);
  }
}

function json(text) {
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

// ---- talking to the board ----

async function refresh() {
  const mine = ++turn;
  let next = "down";
  let data = null;
  try {
    const ask = mode === "ready" && etag ? { headers: { "If-None-Match": etag } } : {};
    const reply = await request("/api/board", ask, GET_TIMEOUT_MS);
    data = json(reply.text);
    if (reply.status === 304) next = "same";
    else if (reply.status === 200 && data && Array.isArray(data.prints)) {
      next = "ready";
      etag = reply.etag;
    } else if (reply.status === 403 && data && ["waiting", "denied", "busy"].includes(data.state)) next = data.state;
  } catch {}
  if (mine !== turn) return;

  if (next === "same") {
    next = "ready";
  } else {
    if (next !== "ready") etag = "";
    if (data && next !== "down") {
      pc = data.pc || pc;
      you = data.you || you;
      code = data.code || "";
    }
    prints = next === "ready" ? data.prints : [];
  }
  mode = next;
  render();
  if (LISTENING.includes(mode)) listen();
  else hush();
}

// Holds the stream open while the page is in view. Every "change" (and every
// open, which may follow a drop) is a cue to look at the board again.
function listen() {
  if (source || reopen || bowedOut || document.visibilityState !== "visible") return;
  const stream = (source = new EventSource("/api/events"));
  stream.onopen = stream.onmessage = () => refresh();
  // Taking the place back would only push the newer page out in turn.
  stream.addEventListener("bye", () => {
    bowedOut = true;
    hush();
  });
  stream.onerror = () => {
    if (stream !== source) return;
    if (stream.readyState === EventSource.CLOSED) {
      // Turned away (no longer allowed, or not asking yet): the board says why.
      source = null;
      reopen = setTimeout(() => {
        reopen = 0;
        if (LISTENING.includes(mode)) listen();
      }, REOPEN_MS);
      refresh();
    } else if (mode !== "down") {
      // Dropped. While the browser opens it again, see whether the PC is still there.
      refresh();
    }
  };
}

function hush() {
  clearTimeout(reopen);
  reopen = 0;
  if (source) source.close();
  source = null;
}

async function askAgain(button) {
  button.disabled = true;
  try {
    await request("/api/ask", { method: "POST" }, GET_TIMEOUT_MS);
  } catch {}
  refresh();
}

// ---- pinning ----

function toast(text, bad = false) {
  const el = $("toast");
  el.textContent = text;
  el.classList.toggle("bad", bad);
  el.classList.add("show");
  clearTimeout(toast.timer);
  toast.timer = setTimeout(() => el.classList.remove("show"), bad ? 5000 : 3000);
}

// Both buttons are off while a pin is on its way.
function setBusy(yes, what) {
  $("photo-btn").disabled = $("write-btn").disabled = yes;
  $("photo-btn").textContent = yes && what === "photo" ? "Pinning…" : "Pin photo";
  $("write-btn").textContent = yes && what === "text" ? "Pinning…" : "Pin text";
}

async function send(body, type, what) {
  setBusy(true, what);
  try {
    const reply = await request("/api/pin", { method: "POST", headers: { "Content-Type": type }, body }, SEND_TIMEOUT_MS);
    if (reply.status === 200) toast(`Pinned on ${on()}`);
    else toast(reply.text.trim().slice(0, 140) || `Couldn't pin that (${reply.status}).`, true);
  } catch {
    toast(`Couldn't reach ${on()}. Is NetBird connected?`, true);
  }
  setBusy(false);
  refresh();
}

// A photo, scaled down to MAX_SIDE and sent as JPEG; small PNGs (screenshots)
// go as they are, sharp.
async function prepare(file) {
  if (file.type === "image/png" && file.size < 8 * 1024 * 1024) return { blob: file, type: "image/png" };
  const bitmap = await createImageBitmap(file);
  const scale = Math.min(1, MAX_SIDE / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement("canvas");
  canvas.width = Math.round(bitmap.width * scale);
  canvas.height = Math.round(bitmap.height * scale);
  canvas.getContext("2d").drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  bitmap.close();
  const blob = await new Promise((resolve) => canvas.toBlob(resolve, "image/jpeg", 0.88));
  if (!blob) throw new Error("encode");
  return { blob, type: "image/jpeg" };
}

$("photo-btn").addEventListener("click", () => $("photo").click());
$("photo").addEventListener("change", async (event) => {
  const file = event.target.files[0];
  event.target.value = "";
  if (!file) return;
  setBusy(true, "photo");
  try {
    const { blob, type } = await prepare(file);
    await send(blob, type, "photo");
  } catch {
    setBusy(false);
    toast("That picture couldn't be read. Try a JPEG or PNG.", true);
  }
});

const sheet = $("text-sheet");
$("write-btn").addEventListener("click", () => {
  $("text").value = "";
  $("text-pin").disabled = true;
  sheet.showModal();
  $("text").focus();
});
$("text").addEventListener("input", () => ($("text-pin").disabled = !$("text").value.trim()));
$("text-cancel").addEventListener("click", () => sheet.close());
$("text-pin").addEventListener("click", () => sheet.close("pin"));
sheet.addEventListener("close", () => {
  const pinIt = sheet.returnValue === "pin";
  sheet.returnValue = ""; // Esc would keep the last value otherwise
  if (pinIt) send($("text").value, "text/plain; charset=utf-8", "text");
});

// ---- go ----

// Once board.js, which draws, is in too.
document.addEventListener("DOMContentLoaded", () => {
  render();
  refresh();
});
// Out of view the stream closes, so the PC holds nothing for a phone in a
// pocket. Back in view, or with a network again, look at once.
function lookAgain() {
  bowedOut = false;
  refresh();
}
document.addEventListener("visibilitychange", () => (document.visibilityState === "visible" ? lookAgain() : hush()));
window.addEventListener("online", lookAgain);
