<p align="center">
  <img src="docs/assets/logo.png" width="112" height="112" alt="Tack app icon">
</p>

<h1 align="center">Snip it. It’s tacked.</h1>

<p align="center"><b>The top of your screen, finally useful.</b><br>
Tack is a small, native pinboard for Windows that hangs just above the top edge of your screen.</p>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9PGM7K7TLC52">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://get.microsoft.com/images/en-us%20light.svg">
      <img src="https://get.microsoft.com/images/en-us%20dark.svg" width="200" alt="Get Tack from the Microsoft Store">
    </picture>
  </a>
</p>

https://github.com/user-attachments/assets/79ab7e55-899b-4da7-8e59-b1ba82084323

- **Snip the way you already do.** Win + Shift + S, Print Screen, or any tool
  that saves to your Screenshots folder. The board drops down, pins it, and
  tucks away again.
- **Get it back in a flick.** Push the pointer against the middle of the top
  edge, or press **Win + Alt + S**. Pick how quick it is: Instant, Normal or Slow.
- **Use it anywhere.** Click to copy, drag it straight into a chat or email,
  double-click to open, press and hold to edit. Drag one along the board to
  put it where you want it.
- **Pin text on purpose.** Select something and press **Win + Alt + C**.
- **Pin any file.** Drop files or folders on the board to keep them at hand.
  They stay where they are; drag one out or copy it to hand over the file.
- **No clutter.** Old snips fade out after a week. **Keep** the ones you need,
  or sweep the rest off at once with the broom (and Undo, if you change your mind).
- **Native and quiet.** The board is drawn by Windows' own compositor, with no
  browser inside, and Settings runs only while it's open. A few minutes after
  the board tucks away, Tack gives its memory back and sits idle in the tray,
  under 10 MB.

<p align="center">
  <img src="docs/assets/hero.png" width="880" alt="The Tack board at the top of a Windows desktop with code, a chart, a chat, a terminal and a film poster pinned on it">
</p>

## Your board, on your phone

Snip on your PC and it's in your pocket. Snap a photo on your phone and it
lands on your PC's board a second later. It works on Wi-Fi, on mobile data,
anywhere, with no cloud in between: your phone talks straight to your PC
through [NetBird](https://netbird.io), a free, open-source private network.

1. Install [NetBird](https://docs.netbird.io/get-started/install) on your PC
   and your phone, and sign in to the same account on both.
2. In Tack's tray menu, choose **Use on your phone…** and switch it on.
3. Scan the QR code with your phone and click **Allow** on your PC.

<p align="center">
  <img src="docs/assets/phone.png" width="880" alt="Tack's Use on your phone settings with a QR code, beside a phone showing the same board in Chrome over 5G">
</p>

Add it to your home screen and it's one tap from then on. Only devices you
allow get in, and your board never leaves your PC.

To lock it down further, add a NetBird
[access policy](https://docs.netbird.io/how-to/manage-network-access) that
lets only your phone reach your PC, on TCP port 7717.

## Make it yours

Open **Settings** from the tray icon, or start Tack again from Start. Make the
board smaller or larger, choose how fast it moves and whether snips fly onto
it, the felt colour (or match your Windows accent), the frame finish and the
paper your notes are written on.
Shortcuts, the phone link, startup and updates live there too.

## Shortcuts

| | |
|---|---|
| **Win + Alt + S** | Show or hide the board. Arrow keys move, **Ctrl** + arrow keys move the print itself, **Enter** copies, **Esc** closes. |
| **Win + Alt + C** | Pin what's selected: text, a link or a picture. |
| **Click** | Copy |
| **Double-click** | Open |
| **Press and hold** | Edit |
| **Drag along the board** | Move it along the row; kept prints stay first |
| **Drag off the board** | Drop it into any app as a file |
| **Right-click** | Keep, Unpin, Show in Explorer and more |

Both shortcuts can be changed in Settings, under **Shortcuts** (the tray menu's **Shortcuts…** goes there).

## Private by design

- Your board stays on your PC. Tack only goes online to ask GitHub whether a
  new version exists (once when it starts, and when you press Check for
  updates; you can turn the check at start off in Settings), and to download
  one when you choose to install it. Updates are signed, and Tack refuses any
  that aren't.
- Text is never read on its own, only when you press Win + Alt + C. Selected
  text is read without touching your clipboard; when the app has to copy (a
  picture, files), your clipboard is put back as it was.
- **Pin pictures you copy** is off by default. Turn it on in Settings under
  **Snips** to pin pictures from other apps, including a browser's **Copy image**.
  To pin selected text, press **Win + Alt + C**.
- Tack's own copies of your snips and notes go to the Recycle Bin when they
  leave the board; your Screenshots folder is never touched.

The details are in [docs/privacy.md](docs/privacy.md).

## Install

Get Tack from the [Microsoft Store](https://apps.microsoft.com/detail/9PGM7K7TLC52),
which also keeps it up to date. Or install it from GitHub:

1. Download **Tack_…_x64-setup.exe** (or **…_arm64-setup.exe** on an ARM PC) from the [latest release](https://github.com/prajjwalyd/tack/releases/latest).
2. Open it. Windows may say **"Windows protected your PC"**, because the installer isn't code-signed yet: click **More info**, then **Run anyway**.
3. Settings opens with a short welcome: Tack is in the tray, and the board waits just above the top of your screen.

Installed from GitHub, Tack updates itself: when a new version is out, Settings
offers it, and one click installs it. Your board stays as it was.

Windows 11, on x64 or ARM. Tack 0.2 also ran on Windows 10; there it stays
on 0.2, since the update needs Windows 11 and leaves 0.2 as it was.

To build it yourself, see [docs/development.md](docs/development.md).

## Credits

Inspired by [Tendedero](https://github.com/alejandrobujan/tendedero) by Alejandro Buján.
Built with C# and .NET, the Windows compositor, and [WinUI 3](https://learn.microsoft.com/windows/apps/winui/winui3/) for Settings.
Settings' welcome is set in [Roboto Serif](https://github.com/googlefonts/RobotoSerif) by the Roboto Serif Project Authors,
under the [SIL Open Font License 1.1](src/Tack.Settings/Assets/Fonts/OFL.txt).

The demo video shows [Erg Chebbi sunset](https://commons.wikimedia.org/wiki/File:Erg_Chebbi_sunset.jpg)
by Thomas Fuhrmann ([CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/)). The film and
series posters in it belong to their studios.

## License

MIT. See [LICENSE](LICENSE).
