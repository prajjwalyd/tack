// The phone board, drawn: the status line, one card per state, the grid of
// prints, the tip, the full-size viewer and copying a note. Reads the state
// phone.js keeps and uses its helpers; phone.js is loaded first.
"use strict";

const PIN_COLOURS = 5; // p0 .. p4 in phone.css: tomato, cobalt, violet, lemon, white
const TIP_KEY = "tack.tip.home-screen";

let view = ""; // which card or grid is on screen
let shown = ""; // what the grid was built from

// ---- drawing ----

const on = () => pc || "your PC";

function render() {
  document.body.dataset.link = { ready: "ok", down: "down", denied: "down" }[mode] || "wait";
  document.title = pc ? `Tack · ${pc}` : "Tack";
  $("where").textContent = `on ${on()}`;
  $("status").textContent = {
    loading: "Connecting…",
    ready: `Connected through NetBird as ${you}`,
    waiting: `Waiting for approval as ${you}`,
    denied: `Not approved as ${you}`,
    busy: "Your PC is busy",
    down: "Not connected",
  }[mode];

  const ready = mode === "ready";
  const next = ready ? (prints.length ? "board" : "empty") : mode === "waiting" ? `waiting:${code}` : mode;
  if (next !== view) {
    view = next;
    shown = "";
    $("board").replaceChildren();
    const card = CARDS[next.split(":")[0]];
    $("state").replaceChildren(...(card ? card() : []));
    $("state").hidden = !card;
  }
  $("board").hidden = next !== "board";
  $("bar").hidden = !ready;
  $("tip").hidden = !ready || Boolean(keep(TIP_KEY));
  if (next === "board") drawBoard();
}

// One calm card per state: a title, one line or one action.
const CARDS = {
  loading: () => [pin(), h("h2", {}, "Connecting…"), h("p", {}, "Looking for your PC through NetBird.")],
  waiting: () => [
    pin(),
    h("h2", {}, "Check your PC"),
    h("p", {}, `Click Allow on ${on()} if it shows this code:`),
    h("p", { class: "code", "aria-label": `Code ${code.split("").join(" ")}` }, code),
  ],
  busy: () => [
    pin(),
    h("h2", {}, "Your PC is busy"),
    h("p", {}, "Other devices are asking right now. Try again in a minute."),
    h("button", { class: "btn felt", type: "button", onclick: () => refresh() }, "Try again"),
  ],
  denied: () => [
    pin(),
    h("h2", {}, `${on()} didn't allow this phone.`),
    h("button", { class: "btn felt", type: "button", onclick: (e) => askAgain(e.currentTarget) }, "Ask again"),
  ],
  down: () => [
    pin(),
    h("h2", {}, `Can't reach ${on()}`),
    h("ul", { class: "check" }, h("li", {}, "NetBird is connected on this phone and the PC."), h("li", {}, "Tack is running with “Use on phone” on.")),
  ],
  empty: () => [pin(), h("h2", {}, "Nothing pinned yet"), h("p", {}, "Snip something on your PC, or pin a photo from here.")],
};

function pin() {
  return h("span", { class: "pin p0", "aria-hidden": "true" });
}

function drawBoard() {
  const key = JSON.stringify(prints.map((p) => [p.id, p.kept, p.text, p.thumb, p.name, p.size]));
  if (key === shown) return;
  shown = key;
  // Pins count from the oldest print, so a new one doesn't recolour the rest.
  $("board").replaceChildren(...prints.map((print, i) => item(print, prints.length - 1 - i)));
}

function item(print, order) {
  const li = h("li", {});
  const head = h("span", { class: print.kept ? "pin kept" : `pin p${order % PIN_COLOURS}`, "aria-hidden": "true" });
  if (print.file) {
    li.append(fileCard(print), head);
    return li;
  }
  const button = h("button", { class: "print", type: "button" });
  if (print.note) {
    const link = Boolean(print.link);
    button.classList.add("note");
    button.append(h("span", { class: "note-text" + (link ? " link" : "") }, print.text || print.link || ""));
    button.setAttribute("aria-label", `${link ? "Link" : "Note"}: ${print.text || print.link}. Tap to copy.`);
    button.addEventListener("click", () => copy(print.link || print.text || "", button));
  } else {
    button.append(h("img", { src: print.thumb, alt: "" }));
    button.setAttribute("aria-label", "Screenshot. Tap to view.");
    button.addEventListener("click", () => openPrint(print));
  }
  li.append(button, head);
  return li;
}

// A file pinned on the PC: its thumbnail, name, type and size. A file
// downloads from the PC when tapped; a folder stays there.
function fileCard(print) {
  const about = [print.type, print.size].filter(Boolean).join(" · ");
  const face = print.thumb ? h("img", { src: print.thumb, alt: "" }) : h("span", { class: "file-blank", "aria-hidden": "true" });
  const words = [face, h("span", { class: "file-name" }, print.name || ""), h("span", { class: "file-about" }, about)];
  if (!print.download) {
    const button = h("button", { class: "print file", type: "button", "aria-label": `${print.name}, folder. Folders stay on the PC.` }, ...words);
    button.addEventListener("click", () => toast("Folders stay on the PC. Pin the files inside to get them here."));
    return button;
  }
  return h("a", { class: "print file", href: print.download, download: print.name || "", "aria-label": `${print.name}, ${about}. Tap to download.` }, ...words);
}

// ---- the tip ----

$("tip-close").addEventListener("click", () => {
  keep(TIP_KEY, "1");
  $("tip").hidden = true;
});

// ---- tap a print or a note ----

function openPrint(print) {
  $("full").src = print.full;
  $("viewer").showModal();
}

$("viewer-close").addEventListener("click", () => $("viewer").close());
$("viewer").addEventListener("close", () => $("full").removeAttribute("src"));

// Plain HTTP pages get no async clipboard API; the old copy command still
// works from a tap.
function copy(text, button) {
  const area = h("textarea", { readonly: "" });
  area.value = text;
  area.style.position = "fixed";
  area.style.opacity = "0";
  document.body.append(area);
  area.select();
  area.setSelectionRange(0, text.length);
  let ok = false;
  try {
    ok = document.execCommand("copy");
  } catch {}
  area.remove();
  if (!ok) return toast("Couldn't copy here. Press and hold the note instead.", true);
  const chip = h("span", { class: "chip" }, "Copied");
  button.append(chip);
  setTimeout(() => chip.remove(), 1400);
}
