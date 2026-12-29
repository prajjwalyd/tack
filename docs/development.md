# Working on Tack

How to build, run and test Tack, and the conventions the code follows.
Tack is small on purpose: a board, prints, pins.

Tack 0.2 was a Rust and Tauri app, and 0.3 a C# and WinUI 3 one. Tack is
now C# and Native AOT in two programs: Tack.exe, which draws its board with
the Windows compositor and no UI framework at all, and Settings, a WinUI 3
program (see [Two programs](#two-programs)). It keeps 0.2's board.json,
folders and phone page, so an update from 0.2 or 0.3 keeps the person's
board.

## Prerequisites

- Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`global.json` pins
  the version; `winget install Microsoft.DotNet.SDK.10`)
- For Native AOT publishing: Visual Studio or its Build Tools with the
  "Desktop development with C++" workload, plus "C++ ARM64 build tools" to
  publish for ARM64
- Optional: Visual Studio 2026, for Settings' XAML Hot Reload and the WinUI
  debugger. Everything builds from the command line without it.
- Optional, for the installer: [Inno Setup 6.7](https://jrsoftware.org/isdl.php)
  (CI pins 6.7.3), and Node.js 20 or later to sign one with a throwaway key

## The dev loop

```sh
dotnet build Tack.slnx                     # everything, Debug
dotnet test --solution Tack.slnx           # the tests
dotnet run --project src/Tack              # run Tack (a debug build; it builds Settings too)
./scripts/check-file-length.ps1            # no file over 300 lines
dotnet publish src/Tack -c Release -r win-x64 -o artifacts/win-x64   # Native AOT, both programs
```

**A debug build never touches your real Tack.** It keeps its data in
`%LOCALAPPDATA%\Tack.Dev` (a `Roaming` folder for board.json and a `Local`
folder for Captures and Notes), and runs under names of its own (mutex,
autostart value, tray tooltip "Tack (development)"), so it runs beside the
installed Tack. Set `TACK_HOME` to a folder to use that instead, for any
build. To try the app on a copy of your board, copy `%APPDATA%\Tack\*` into
`<TACK_HOME>\Roaming` and `%LOCALAPPDATA%\Tack\*` into `<TACK_HOME>\Local`.
The copied board.json still names your real files; the app reads them but
only ever recycles files inside its own folders.

A release build uses the real folders and names: run one only with
`TACK_HOME` set, or with the installed Tack quit. With `TACK_HOME` set it
leaves the Run value alone and never checks for or installs updates, but it
uses the real single-instance mutex (so quit the installed Tack first)
unless `TACK_DEV_INSTANCE` names one of its own, and its startup sweep still
sends leftovers older than 8 days in that folder to the Recycle Bin. Debug
builds never check for updates.

Debug builds trace to the debugger's output and stderr with a `tack` prefix
(`DevTrace`); a Settings that Tack started traces to Tack's stderr. Release builds trace nothing. Started from a packaged app
(Windows Terminal, say), Tack starts itself again outside that package and
its trace goes with it; set `TACK_STAY_IN_PACKAGE=1` to keep it in the
terminal.

### Pictures and measurements

The scripts in `scripts/dev` run a build on a throwaway copy of
`%LOCALAPPDATA%\Tack.Dev` and look only at Tack's own windows, never the
rest of the screen:

- `board-shot.ps1`: brings the board down and saves a PNG of it (debug
  builds; `TACK_DEBUG_SHOW`, `TACK_DEBUG_SHOT`).
- `settings-shot.ps1 -Section <id> [-Theme dark] [-Welcome]`: starts a development
  Tack, then Tack.Settings.exe beside it at a group or the phone page, and
  saves a picture of the Settings window alone (debug builds;
  `TACK_DEBUG_SETTINGS*`, which Settings reads). `-Section all` saves one of
  the top, each group and the phone page from one start; `-Welcome` marks the
  copy as a first start's, so the welcome shows.
- `measure.ps1 -Exe <published Tack.exe>`: measures a Release build: start
  to the tray, the first reveal, memory at rest, shown and tucked, wake-ups
  and the CPU for 20 reveals. It shows and hides the board by posting the
  toggle shortcut's message to Tack's own window, so the board comes down
  on screen while it runs.
- `measure-reveal.ps1 -Exe <Tack.exe>, <another Tack.exe> -Harness <Tack.Board.Harness.exe>`:
  measures Release builds against each other, interleaved, with medians of
  `-Runs` (3), on synthetic homes of 0, 8 and 45 prints (`-Size` sets the
  board's size in them): memory tucked and never revealed, shown, and
  tucked 10 s after the board let go of everything (`TACK_DEBUG_GRACE_MS`
  shortens the grace for a build run with `TACK_HOME`), wake-ups per thread
  and the CPU time over 60 s tucked and shown (flagged when the mouse or keyboard was used
  meanwhile: measure that run again), the cold and warm reveal to the
  first pixel (one screen pixel inside the board), and Settings from
  start to visible. Everything is read from
  outside with `NtQuerySystemInformation`, so measuring never wakes Tack,
  and each build runs under `TACK_HOME` and a `TACK_DEV_INSTANCE` of its
  own, so it runs beside the installed Tack.
- `measure-board.ps1 -Exe <published Tack.Board.Harness.exe>`: the
  composition board's memory idle, shown and after it lets go, its
  reveals to their first commit, its wake-ups while shown and still, and
  its CPU while wheel notches are posted to it, read from outside without
  waking it. `-Hover` also rests the real pointer on a print for 3 s, and
  `-HarnessArgs` passes more options (`"--reduced"`, say).
  The harness (`src/Tack.Board.Harness`) stands in for the app with logged fake actions, and tells
  the board what happened through a real `BoardFeed`: a click, Keep,
  unpin, the menu, a drag out or a drop on the board is written to its
  `--log`, never done (the clipboard is never touched; a drag out carries
  a throwaway copy from `%TEMP%\tack-board-harness-drags`). Ctrl+Alt+Shift
  with F7 flies a fake snip in, F4 with the one-time tip, F6 drops a print
  and F5 shows a notice; the messages in `HarnessWindow.Command` do these
  and more (a keep, a copy, an empty board, and stills of each motion: a
  flight, the tip, the notice, a clear, a fall, a quiet unpin, a keep, a
  reorder and a reveal, over a curtain of the harness's own, with any other
  program's window above it blacked out; but for the flight and the tip,
  the first still shows the board before it; quick reveals and tucks with
  the board's reach probed, as `stress-reveal.ps1` asks; and films of a
  snip flying in, every frame, onto the board down, two at once, or with
  the board coming down for it; and films of the previews a change in
  Settings plays: the board sliding down, swinging down, or coming down
  for a card that flies in from the middle of the screen, from a tucked
  board, and going up and down again the new way from a board that is
  down, as Settings holds it; and films of a clear, as wide as the board,
  each frame saying how long the UI thread took to answer and how many
  frames the desktop composed). Stills of a print dragged
  along the row (dropped two places on, held at the board's side while the
  row scrolls, given up with Esc or by a tuck, and pulled down off the board
  into a drag out) post the drag's mouse messages to the board's own input
  window, so the real pointer never moves; a drag out they lead to is
  logged and never handed to OLE. The press holds the mouse capture, so
  moving the real pointer over the board meanwhile joins in. With
  `--keyboard` a reveal by the hotkey takes the keyboard as the app gives
  it; without, the keyboard is never moved.
  `--size PERCENT` draws the board at a size of the Size setting; its
  pictures (F8, `--shot`) and stills lie over the curtain, and another
  program's window above it is blacked out.
  `--uia PID tree` draws no board: the harness is a UI Automation client
  and dumps the screen-reader tree of that process's windows (also `focus`,
  `point X Y`, `select N`, `invoke NAME [N]` and `listen SECONDS`, which
  logs focus, selection, structure, property and notification events).

A debug Tack also opens Settings, as its tray does, when its own window is
posted `DevSettingsOpen.Message` (wParam 1 opens it quietly), since a script
cannot drive the tray menu.

They set `TACK_DEBUG_NO_SWEEP=1` (debug builds: no Recycle Bin sweep on the
copy) and `TACK_DEV_INSTANCE`, which gives a debug build (or a Release
build with `TACK_HOME`) a single-instance name and a pipe of its own so
several can run at once.

To try the phone board without a phone or the real network, a debug Tack
run with `TACK_HOME` reads NetBird's status from the file
`TACK_DEBUG_NETBIRD` names (as `netbird status --json` writes it) instead of
asking NetBird. Give this PC and its peers loopback addresses there (this PC
at `127.77.17.1`, a phone at `127.77.17.2`) and the board is served on
loopback only, and

```sh
curl -N --interface 127.77.17.2 -H "Accept: text/event-stream" http://127.77.17.1:7717/api/events
```

is then that phone listening for changes. Allow it in the home's board.json
(`phone.devices`), or answer it in Settings. Release builds have no such
switch.

The asset generators under `scripts/` (`icon`, `felt`, `board-assets`,
`board-chrome`, `sounds`, `fonts`) remake the board's art and sounds in
`src/Tack.Board/Assets`, the icon in `src/Tack/Assets` and the welcome's
Roboto Serif faces in `src/Tack.Settings/Assets/Fonts`, and are rarely
needed; each says at its top what it needs (Python with Pillow, Node, uv, or
Chrome or Edge).

## Code style

- **One type per file, and short files.** A file over 300 lines fails CI
  (`scripts/check-file-length.ps1`); split it into smaller types instead. A
  folder is a namespace: `src/Tack.Windows/Shell/TrayIcon.cs` is
  `Tack.Windows.Shell.TrayIcon`.
- **Layers, dependencies pointing down:** `Tack.Core` (logic, no Windows
  APIs, unit tested), `Tack.Windows` (Win32 and WinRT, through CsWin32,
  and Tack's own message loop), `Tack.Link` (the messages between the two
  programs), `Tack.Services` (what Tack does, with no UI framework: it
  reaches the UI thread through `IUiQueue` and the board through
  `IBoardHost`, `IBoardActions` and `BoardFeed`), `Tack.Board` (the board,
  drawn with `Windows.UI.Composition`, Direct2D, DirectWrite and WIC, with
  its own input and UI Automation provider, and no XAML), and on top the
  two programs (see below). No MVVM framework, no dependency injection
  container.
- **Nothing periodic while idle.** Tack.exe's UI thread sleeps in its
  message loop (`MessageLoop`, in `MsgWaitForMultipleObjectsEx`) until
  Windows has something for it: a message, input, or an APC. Timers are
  one-shot (`IUiTimer`: a debounce, a delay, the board's grace) and never
  repeat on their own; motion runs in the compositor, not in Tack. A
  tucked Tack wakes for nothing, and neither does a board that is down
  and left alone: the board's input window says when the pointer reaches
  it and when it leaves (`WM_MOUSELEAVE`, asked for again whenever the
  window shows or its region changes, so a pointer that never moved over
  it is heard too; fresh from the edge its region also holds the way from
  the strip to the board, `EdgeApproach`), the window that took the
  keyboard for the shortcut says when another is activated (when a click
  did it, the hook below decides, so a click on the tray icon does not
  tuck the board only for the icon to bring it straight back), an
  out-of-context `EVENT_SYSTEM_FOREGROUND` hook says when another window
  comes to the front (a click elsewhere, or a full-screen app), and
  whether a button was held off the taskbar as it did, an
  appbar that takes no room (`ABM_NEW` only, never `ABM_SETPOS`) hears
  the shell's `ABN_FULLSCREENAPP` while edge reveal is on, and the app
  says when something holding the board down lets go; the edge poller
  looks once then, and once more when the leave delay runs out. It
  counts the pointer on the board only while a window of Tack's is under
  it (`WindowFromPoint`), so a window over the board is off it, and a
  press on the board (which holds the pointer) keeps the board down until
  its button is up, whatever has the poller look meanwhile. Undo after a
  clear keeps it down while the notice offers it, wherever the pointer
  goes (though a click elsewhere or a full-screen app still sends it up),
  and the app says when Undo goes, so a pointer off the board by then
  tucks it a leave delay later; pressed, its prints come back and the
  board stays to show them, as it does for new ones. Settings holds it
  down while it has the keyboard, and letting go also ends the wait for the
  pointer's first visit that a reveal by the shortcut or the tray starts, so
  a board the pointer never came to goes up too. There are two exceptions. A
  mouse button held on the taskbar keeps a board down that was about to go
  up, since on the tray icon it toggles the board as it comes up; nothing
  tells Tack of that release, so the poller looks once every leave delay
  until then. And fresh from the edge under a taskbar docked at the top, the
  strip the pointer came from lies above the board's window, where no
  window of Tack's can say when the pointer leaves, so while it rests
  there the poller looks once every leave delay, and the board goes up
  no later than a leave delay after it has gone. The
  pointer is followed only while it rests on the top edge, for the
  reveal's dwell. The edge strips look after themselves the same way, on
  display, session, power, foreground and full-screen notifications
  (`StripWatch`), with none on a monitor where a full-screen app is in
  front. Each monitor counts on its own (`FullScreenMonitors`): in front
  on a monitor is the first window from the top of the z-order that shows
  on it, passing over topmost windows that leave some of it uncovered, so
  a video full screen on one monitor keeps the edge and the board off that
  monitor only, whichever window has the keyboard. The shell's word on
  full screen may cover the main monitor only, and a window that already
  has the keyboard going full screen (a browser's F11) brings nothing to
  the front, so the edge asks the monitor the pointer reached as it gets
  there, a walk of the windows that costs a fraction of a millisecond and
  nothing before. Following the window in front's moves instead
  (`EVENT_OBJECT_LOCATIONCHANGE` on its thread) was measured and left
  out: the pointer's and the caret's moves over that window come with
  it, some 40 a second while the mouse moves.
  The phone board is the same: Tack hears of a phone's request from its
  listening socket, and of NetBird from NetBird's own service, which, while
  the switch is on, streams its status to Tack over its local pipe (the
  DaemonService's SubscribeStatus, gRPC over HTTP/2 from .NET's own
  HttpClient, with the few fields Tack reads taken by hand from the
  protobuf): one message at once, then one per change, and nothing in
  between. When the service stops, Tack waits for Windows to say it started
  again (`NotifyServiceStatusChange`, whose answers come as APCs to the UI
  thread in the message loop's alertable wait, so the watch has no thread of
  its own) or for an address to change. The phone page, rather than asking
  every few seconds, holds one long-lived request (Server-Sent Events) on
  which Tack writes only when the board changes. With no page open, it adds
  no timer and no wake-up.
- **One pipe, one writer.** Tack and Settings talk over one named pipe and
  nothing else, in the messages of `Tack.Link` (records, source-generated
  JSON, a protocol version). Tack is the only one that changes settings or
  writes board.json: Settings asks, Tack applies, saves and tells. A new
  message goes in `Tack.Link` with a round-trip test, and changing one's shape
  raises `LinkProtocol.Version`.
- **Use what Windows and .NET provide** before writing Win32 by hand, and
  never poll where Windows can notify.
- Every type starts with a `<summary>` saying what it is for. Comments
  explain why, not what.
- Warnings are errors, `.editorconfig` holds the style, and everything must
  stay Native AOT compatible: no reflection-based JSON or binding.
- Package versions live in `Directory.Packages.props` only.
- Use the domain words: the **board**, a **print** (one pinned screenshot),
  its **pin**, a **capture** (from the clipboard) versus a **screenshot
  file** (from the folder), **reveal** and **tuck**.
- The app's only outgoing connection is the update check and download (one
  HTTPS endpoint, signature-verified). There are no analytics and no
  fetching of anything else. The only listening is the phone board, on the
  NetBird address alone, when the user switches it on. Keep it that way, and
  keep `docs/privacy.md` true when it changes.

CI builds, tests, checks file lengths, publishes with Native AOT for x64
and ARM64 and compiles an unsigned installer from each, on every push to
`main` or a `port/` branch and on every pull request. The AOT builds and
installers are kept as artifacts for a week.

## Two programs

Tack is two programs in one folder:

- **Tack.exe** (`src/Tack`) runs all the time, in the tray: the board,
  captures, shortcuts, the phone board and updates. It owns board.json and
  Settings' pipe (`src/Tack.Services/Link`). It has no UI framework: its
  composition root (`Resident`) wires the services on one single-threaded
  COM thread running `MessageLoop`, and the board (`CompositionBoard`)
  makes its windows, compositor and GPU devices only when it is revealed:
  the frame first (the bare felt comes down at once) while a worker
  thread makes the devices (D3D11 single-threaded) and decodes the prints,
  which are drawn when ready and fade in. After a tuck it keeps everything for
  a grace of 2 minutes, so the next reveal is warm, and then lets it all go.
- **Tack.Settings.exe** (`src/Tack.Settings`) is the Settings window, a WinUI 3
  program. Tack starts it when Settings is opened (the tray, a device asking
  to use the board, Tack started by hand, its very first start)
  with `--page <id>`, and `--quiet` to show it without taking the keyboard,
  and it quits when its window closes or the pipe does. WinUI never gives
  back a closed window's memory, so a program that ends is how Settings
  costs Tack nothing between opens. Opened again while open, Tack
  sends it `ShowPage` and lets it come to the front. There is one Settings per
  Tack (`AppIdentity.SettingsMutexName`); started by hand with no Tack
  running, it says so and offers to start one.

Starting Tack while it runs (Start, the desktop, the exe) opens Settings in
front: the new process finds the running Tack's hidden window by its class
and its title, `AppIdentity.WindowName` (which names the copy, so a
development Tack never answers the installed one), lets that process take
the foreground (`AllowSetForegroundWindow`; it may, having just been started
by the person) and posts it a registered message (`SecondLaunch`), then
leaves. Started by hand while it is not running, Tack opens Settings too, so
opening it always shows something. A start nobody waits for passes
`--background` (`QuietStart`) and stays in the tray: the Run value at sign-in,
the installer's restart after an update, and Settings starting its Tack. The
Store build's startup task cannot pass it, so there Tack asks Windows why it
was started (`StartedByHand`). The very first start on a PC, one that finds no board.json at all
(`FirstStart`; an upgrade from 0.2 or 0.3 has one, and so does every later
start), saves `welcome: true` and opens Settings, which shows a
welcome at the top and tells Tack at once that it has, so it is shown once.
The welcome is set in Roboto Serif, two static faces cut down to Latin by
`scripts/fonts/make-serif.ps1` and shipped with Settings only.

The board's size (Settings, Board, Size; `boardSize` in board.json, one of
`BoardSizes.Stops`) scales where the board is placed: `Placement.Scale` is
the monitor's DPI times the size, so the board lays out in the same logical
px and draws everything, its words and pictures, at that scale, and a
change while it is down lays it out again at once (`Reveal.Resize`).
Settings sits below a board of the size it is drawn at.

The speed (Settings, Board, Speed) is one row of numbers in
`RevealSpeedTimes`: what every motion is multiplied by, the rest at the top
edge, the stay and the leave delay. Whatever arrives, a capture, a note, a
file or the prints Undo brings back, the board stays down until it has landed
(`Landing`, from the motions' own lengths) and the speed's stay after that,
so about 0.8, 1.6 and 3 s in all for a capture that flies in. Time to read
words and a gesture's times never follow the speed.

Changing a motion setting in Settings shows it on the live board
(`Previews`, `MotionPreviews`): turning Slide on or off brings the board
down the new way, as a new print's peek, and lets it go up after a hold of
about a second; turning the flight on flies a card in from the middle of the
screen Settings is on: the newest print with a picture, flown again onto its
own place, or on an empty board a blank card that is never pinned. A board
already down, as Settings holds it, goes up and comes down again the new way
there. Nothing is saved, nothing takes the keyboard, and nothing plays with
Windows' animation effects off. Only a change from Settings plays one;
starting Tack or reading board.json never does.

The pipe is named after `AppIdentity.LinkName` and the user's SID, so a debug
build or a `TACK_DEV_INSTANCE` copy has its own and never reaches the
installed Tack. Only the user may open it (its ACL), Tack makes it first or
not at all, and Settings checks that the pipe it reached is the user's. Tack
serves one Settings at a time and waits for the next with an overlapped wait:
no thread, no polling. Settings says `Hello` with its protocol version; Tack
answers with a `Snapshot` (the settings, the phone board, updates, its
version, the board's monitor) or, for another version, `Mismatch`. Then
Settings sends changes and Tack sends what changed. Each message is its
length (4 bytes, little-endian) and that much UTF-8 JSON, at most 1 MiB.
When Settings goes, however it goes, Tack lets go of the board and the
shortcuts it held.

Publishing `src/Tack` publishes Settings into the same folder (a target in
`Tack.csproj`). Only Settings carries the Windows App SDK, and its own
`.pri`; Tack.exe needs neither. A debug build keeps each in its own
project's `bin`, and each finds the other there; building Tack builds
Settings first.

## The social preview

`docs/assets/social-preview.png` (1280 × 640) is what GitHub shows when the
repository is linked, but a file in the repository is not enough: a
maintainer has to upload it under the repository's **Settings › General ›
Social preview** each time it changes.

## The installer

`installer/Tack.iss` is an [Inno Setup](https://jrsoftware.org/isinfo.php)
script (its Pascal code is in `installer/code/`). It builds one installer per
architecture from a Native AOT publish folder:

```powershell
dotnet publish src/Tack -c Release -r win-x64 -o artifacts/win-x64
./scripts/release/Build-Installer.ps1 -PublishDir artifacts/win-x64 -Arch x64
# artifacts/installer/Tack_X.Y.Z_x64-setup.exe
```

The version comes from `Directory.Build.props`, and a compiler warning fails
the build. CI compiles both installers, unsigned, on every push.

**Never run the installer on a PC whose installed Tack you want to keep.**
It installs into `%LOCALAPPDATA%\Tack` and replaces whatever Tack is there,
0.2 included, with its Apps entry. Try it in Windows Sandbox or a virtual
machine.

What it does:

- Installs per user, without elevation, into `%LOCALAPPDATA%\Tack`, with a
  Start menu shortcut "Tack" and an Apps entry "Tack". The `AppId` GUID in
  `Tack.iss` is how every later installer finds this installation: it never
  changes.
- Needs Windows 11. The x64 installer also runs on ARM64 Windows 11.
- Ends a running Tack, and its Settings, before it replaces files: an
  update first waits up to 10 s for the updater's Tack to quit (Settings
  quits with it), then ends them; run by hand, it asks. It finds them by the
  paths of their exes, so a development build keeps running.
- Takes 0.2's updater arguments as well as Inno's own:

  | Argument | Meaning |
  |---|---|
  | `/P` | passive: a progress window and no questions |
  | `/UPDATE` | an update: keeps everything of the person's, and does not bring back a deleted Start menu shortcut |
  | `/R` | starts Tack when done |
  | `/ARGS …` | ignored, with everything after it |

  Inno decides whether it is silent before any script runs, and does not let
  a script start Setup again, so `/P` is an ordinary run that skips every
  page and presses Next on the Ready page itself (`installer/code/Passive.iss`).
  NSIS's `/S` is not taken; for a silent install pass Inno's `/VERYSILENT`.
- Uninstalling ends Tack and Settings, removes their files, the Start menu
  shortcut and the Run value `Tack`, and asks one question, with "Delete
  the application data" unticked. Apps runs the uninstaller with `/SILENT /ASK`: `/SILENT`
  leaves out Inno's own "Are you sure?" and "was removed" boxes, and `/ASK`
  asks Tack's question all the same (run `unins000.exe` by hand and Inno
  asks too). Only when the box is ticked does it delete `%APPDATA%\Tack`
  and `%LOCALAPPDATA%\Tack` (the board, captures and notes), and never when
  the uninstaller is run with `/UPDATE`, or silently without `/ASK`. An
  update never runs the uninstaller.
- Setup and the uninstaller write a log to `%TEMP%` every run ("Setup Log
  …"), the first thing to ask for when an update goes wrong.

### The bridge from Tack 0.2

Installed copies of 0.2 update through the Tauri updater, and the first C#
release reaches them as an ordinary update: the same feed, the same key, and
an installer that takes 0.2's arguments.

1. 0.2 reads `latest.json`, checks the installer's signature with the key
   built into it, and that the signed version is the announced one.
2. It saves the installer in `%TEMP%`, starts it with `/P /UPDATE /R /ARGS`
   and quits.
3. The installer shows its progress and nothing else, waits for 0.2 to be
   gone (ending it if it is not), and installs `Tack.exe` over `tack.exe` (names compare without
   case, so it is the same file).
4. Then it removes what only 0.2 used: its `uninstall.exe`, its Apps entry
   `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tack`, the key
   `HKCU\Software\tack\Tack` (and `HKCU\Software\tack` if that leaves it
   empty), and the WebView2 folders `%LOCALAPPDATA%\Tack\WebView2` and
   `%LOCALAPPDATA%\app.tack.board`. 0.2's Start menu shortcut has the same
   name as the new one and is replaced. If 0.2 was installed somewhere else
   by hand, its `tack.exe` there goes too.
5. It keeps `%APPDATA%\Tack` (board.json), the Captures and Notes in
   `%LOCALAPPDATA%\Tack`, and the Run value `Tack`, which the new Tack
   rewrites at start. Then it starts Tack.

From then on the C# updater installs the next versions, with the same
arguments. On Windows 10 the installer changes nothing: with `/UPDATE` it
starts 0.2 again (if `/R`) and exits with an error code; run by hand it says
that Tack needs Windows 11. 0.2 there keeps offering the update.

CI checks the bridge on every push (the `upgrade` job in `ci.yml`, once from
0.2.0 and once from 0.2.1), and the update from 0.3 too (from 0.3.1, the
C# Tack with the XAML board, through the same steps; its updater quits as
Tack does, and Setup removes the `Tack.pri` 0.3 had) and from the
latest release, looked up on each run. On a clean runner it installs the released 0.2
with a board (a capture, a note, a kept picture, every setting changed, a
phone, Start with Windows), starts it, and runs this build's x64 installer
with `/P /UPDATE /R /ARGS` while 0.2 quits, as 0.2's updater does. It then
checks that nothing of 0.2 is left, that the board, files, settings and Run
value are as they were, and that the new Tack started. It updates once more
as the C# updater does, uninstalls silently (data kept), and uninstalls
through the uninstaller's own dialog with "Delete the application data"
ticked (data gone). Setup's logs are kept as the `upgrade-logs-*` artifact.
The scripts are in `scripts/upgrade`. They refuse to run anywhere but a
GitHub runner or a machine where `TACK_THROWAWAY_MACHINE=1` is set: they
replace the installed Tack.

What CI cannot check is 0.2 finding the update itself (it reads only the
release marked Latest) and Windows 10. Those are checked by hand on a
virtual machine.

## The Store build

The Microsoft Store gets the same two programs as an MSIX package, under the
identity reserved for "Tack - Pinboard" (`installer/msix/Package.appxmanifest`):

```powershell
./scripts/release/package-msix.ps1                    # publishes x64 and arm64, packs both, bundles them
./scripts/release/package-msix.ps1 -Arch x64 -PublishDir artifacts/win-x64
# artifacts/msix/Tack_0.4.3.0_x64.msix, or Tack_0.4.3.0.msixbundle for both
```

The package version is the app's with a fourth part of 0. The logos come
from `docs/assets/logo.png` (`uv run installer/msix/logos.py`), and the
small one's exact sizes from `Tack.ico`, so the taskbar, Start and search show
the installed app's icon. Windows finds them through the package's
`resources.pri`. Settings reads that in place of its own `Tack.Settings.pri`,
so the script puts all of it in there too: with the logos alone, no Settings
page loads. The packages are unsigned, as Partner Center wants;
publishing for ARM64 needs the C++ ARM64 build tools. A release run packs
both from its own builds and keeps them with the run, as the `store-x64` and
`store-arm64` artifacts, for uploading to Partner Center.

Running as its own package (`TackPackage.Packaged`), Tack:

- never checks for updates, and the tray and Settings show no update
  controls: the Store updates it;
- starts with Windows through the package's startup task `TackStartup`
  (off until turned on in Settings or the tray) instead of the Run value.
  Someone who turns it off in Windows Settings › Apps › Startup has to turn
  it on there again, and Settings says so;
- keeps its data in the package: board.json in
  `%LOCALAPPDATA%\Packages\PrajjwalYadav.Tack-Pinboard_<id>\LocalCache\Roaming\Tack`,
  Captures and Notes in `…\LocalCache\Local\Tack`. That is where Windows
  sends a packaged app's AppData writes anyway; Tack names the folders by
  their real paths so a print opened in another app, dragged out or copied
  is a file that app can see. Uninstalling the Store build deletes them;
- does not relaunch itself out of its own package, as it does out of
  another app's.

With both the installer's Tack and the Store's installed, each has its own
board: the Store build never reads `%APPDATA%\Tack` or `%LOCALAPPDATA%\Tack`,
and uninstalling either leaves the other's data alone. Run one at a time,
and turn Start with Windows on in only one of them: both use the same
single-instance name, but whether Windows lets the two see each other's is
not something to count on.

Trying a package on a PC means installing it, which needs it signed with a
certificate the PC trusts. On a test PC or virtual machine, not one whose
Tack you want to keep:

```powershell
# Once: a self-signed certificate whose subject is the manifest's Publisher.
$cert = New-SelfSignedCertificate -Type Custom -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My `
    -Subject 'CN=EC7E7D75-66FC-4967-BA11-FD56F1CA6F09' -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
Export-Certificate -Cert $cert -FilePath artifacts\msix\test.cer
Import-Certificate -FilePath artifacts\msix\test.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople   # as administrator
# Each time: sign a copy and install it.
Copy-Item artifacts\msix\Tack_0.4.3.0_x64.msix artifacts\msix\test.msix
& "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe" sign /fd SHA256 /sha1 $cert.Thumbprint artifacts\msix\test.msix
Add-AppxPackage artifacts\msix\test.msix
```

Remove it with `Get-AppxPackage PrajjwalYadav.Tack-Pinboard | Remove-AppxPackage`,
and the certificate from both stores when done. The Windows App
Certification Kit (`appcert.exe test -appxpackagepath <signed .msix> -reportoutputpath report.xml`,
as administrator, from `Windows Kits\10\App Certification Kit`) installs
the package to test it, so it belongs on the same test PC.

## Releases

Push a tag that matches `<Version>` in `Directory.Build.props` (`vX.Y.Z` for
`X.Y.Z`). The release workflow (`.github/workflows/release.yml`):

1. checks the tag against the version and creates a **draft** release;
2. per architecture, publishes with Native AOT, compiles the installer,
   signs it for the updaters and attaches it and its `.sig` to the draft;
3. writes `latest.json` from the two signatures, in 0.2's shape, and
   attaches it;
4. checks `latest.json` (`scripts/release/Test-LatestJson.ps1`): the
   version, both builds from this release with their `.sig` files, and
   signatures made for this version, for that file, with the key the app
   trusts. A wrong file fails the run.

Nothing reaches anyone until a maintainer publishes the draft: every
installed Tack, 0.2 and the C# app alike, reads
`releases/latest/download/latest.json`, which GitHub points at the newest
published (non-draft, non-prerelease) release.

The workflow's steps are scripts in `scripts/release/`, so each can be run
on its own PC: `Build-Installer.ps1`, `Sign-Installer.ps1`,
`New-LatestJson.ps1`, `Test-LatestJson.ps1`, and `Install-InnoSetup.ps1`
(for CI; it checks the download against a pinned SHA-256).

### The updater key

The installers are signed with the updater key, a minisign key pair made by
the Tauri CLI, the same one 0.2's releases were signed with. Its public key
is in `src/Tack.Core/Updates/UpdateTrust.cs` (and is built into every
installed 0.2); every installed Tack accepts updates signed by the matching
private key and nothing else. The signature also carries the version
(`tauri signer sign --app-version`), and the updaters refuse an update whose
`latest.json` announces another. The repository secrets:

- `TAURI_SIGNING_PRIVATE_KEY`: the private key's contents.
- `TAURI_SIGNING_PRIVATE_KEY_PASSWORD`: its password.

They reach the signing step only, not the whole job; the Tauri CLI
(`@tauri-apps/cli` 2.12.1, pinned in `Sign-Installer.ps1`) is downloaded in
an earlier step and runs offline while the key is in the environment. The
tag's code is what is built. **Keep a backup of the private key and its
password** outside GitHub (a password manager); the secrets cannot be read
back. Never commit the key, paste it in an issue or a log, or put it on a
shared drive.

If the private key is lost or leaked, installed copies cannot be updated by
the usual route, because they only accept the old key and the key is built
into them:

1. Generate a new pair, put the new public key in `UpdateTrust.cs`, replace
   the two secrets, and release a version signed with it.
2. Copies that already have the old public key will not install it: tell
   people (the README, the release notes) to download and run the new
   installer once by hand. After that, updates work again. A copy of 0.2
   can only move this way.
3. If the key leaked rather than was lost, treat any release signed after
   the leak as suspect, publish the new one at once, and say so in the
   notes; whoever has the old key can sign an update that old copies accept
   until they have moved to the new one.

### Rehearsing a release

Everything but the real key can be tried on your own PC, in a scratch
folder outside the repository, with a throwaway key that no installed Tack
trusts. Never use the real key for this.

```powershell
$scratch = "$env:TEMP\tack-rehearsal"
npx @tauri-apps/cli@2.12.1 signer generate --ci -p throwaway -w "$scratch\test.key"

dotnet publish src/Tack -c Release -r win-x64 -o "$scratch\win-x64"
$exe = ./scripts/release/Build-Installer.ps1 -PublishDir "$scratch\win-x64" -Arch x64 -OutputDir $scratch
# The arm64 installer, as a script check only (these are x64 binaries):
./scripts/release/Build-Installer.ps1 -PublishDir "$scratch\win-x64" -Arch arm64 -OutputDir $scratch

./scripts/release/Sign-Installer.ps1 -Fetch
$env:TAURI_SIGNING_PRIVATE_KEY_PATH = "$scratch\test.key"
$env:TAURI_SIGNING_PRIVATE_KEY_PASSWORD = 'throwaway'
./scripts/release/Sign-Installer.ps1 -Installer $exe -Version 0.4.3
./scripts/release/Sign-Installer.ps1 -Installer "$scratch\Tack_0.4.3_arm64-setup.exe" -Version 0.4.3

./scripts/release/New-LatestJson.ps1 -Version 0.4.3 -Tag v0.4.3 -Repository prajjwalyd/tack `
    -X64Signature "$exe.sig" -Arm64Signature "$scratch\Tack_0.4.3_arm64-setup.exe.sig" -OutFile "$scratch\latest.json"
./scripts/release/Test-LatestJson.ps1 -Path "$scratch\latest.json" -Version 0.4.3 -Tag v0.4.3 `
    -Repository prajjwalyd/tack -PublicKey (Get-Content -Raw "$scratch\test.key.pub")
```

Without `-PublicKey`, `Test-LatestJson.ps1` checks against the real key and
says the throwaway one is wrong, as the release workflow would. The
installer itself and the bridge are tried by CI's `upgrade` job (see
[The bridge from Tack 0.2](#the-bridge-from-tack-02)), never on your own PC.

### Authenticode

The installers are not code-signed yet, so SmartScreen warns on a first run.
The release workflow has a skipped step marking where it goes: once there is
a certificate (Azure Artifact Signing, or an OV certificate), sign through
Inno Setup's SignTool so the uninstaller inside Setup is signed too, and
before the updater signature, which covers the file's final bytes.
