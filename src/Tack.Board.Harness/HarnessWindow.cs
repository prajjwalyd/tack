using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Harness;

/// <summary>
/// The harness's hidden window and the thread's message loop. It hears its
/// hotkeys (Ctrl+Alt+Shift with F9 reveals or tucks, F8 saves a picture, F7
/// flies a snip in, F6 drops a print, F5 shows a notice, F4 flies a snip in
/// with the tip) and the scripts' messages, every <see cref="Command"/>, posted to the window whose
/// handle it logs (or found by its class, <see cref="ClassName"/>).
/// </summary>
static unsafe class HarnessWindow
{
    public const string ClassName = "TackBoardHarness";

    /// <summary>The scripts' messages, from WM_APP + 1.</summary>
    public enum Command
    {
        Reveal = 1,
        Tuck,
        EndGrace,
        LoseDevice,
        Picture,
        Quit,
        Toggle,
        Snip,
        SnipWithTip,
        Fall,
        Quiet,
        Notice,
        Keep,
        Copy,
        Empty,
        StillSnip,
        StillTip,
        StillNotice,
        Still,
        Clear,
        Undo,
        StillClear,
        StillQuiet,
        StillFall,
        StillKeep,
        StillReorder,
        StillReveal,
        StillStress,
        FilmSnip,
        FilmTwoSnips,
        FilmTuckedSnip,
        StillDrag,
        StillDragEdge,
        StillDragCancel,
        StillDragOut,
        StillDragTuck,
        FilmPreviewSlide,
        FilmPreviewSwing,
        FilmPreviewFlight,
        FilmPreviewReplay,
        FilmClear,
    }

    /// <summary>Each hotkey (with Ctrl+Alt+Shift) and what it does.</summary>
    static readonly (VIRTUAL_KEY Key, Command Command)[] Keys =
    [
        (VIRTUAL_KEY.VK_F9, Command.Toggle),
        (VIRTUAL_KEY.VK_F8, Command.Picture),
        (VIRTUAL_KEY.VK_F7, Command.Snip),
        (VIRTUAL_KEY.VK_F6, Command.Fall),
        (VIRTUAL_KEY.VK_F5, Command.Notice),
        (VIRTUAL_KEY.VK_F4, Command.SnipWithTip),
    ];

    static Action<Command>? s_handler;

    /// <summary>Makes the window and runs the loop until <see cref="Quit"/>; <paramref name="handler"/> hears every command.</summary>
    public static void Run(Action<Command> handler)
    {
        s_handler = handler;
        var instance = PInvoke.GetModuleHandle((PCWSTR)null);
        HWND hwnd;
        fixed (char* name = ClassName)
        {
            var windowClass = new WNDCLASSEXW { cbSize = (uint)sizeof(WNDCLASSEXW), lpfnWndProc = &WndProc, hInstance = instance, lpszClassName = name };
            if (PInvoke.RegisterClassEx(&windowClass) == 0)
            {
                throw new Win32Exception();
            }
            // Top-level and hidden rather than message-only, so FindWindow finds it.
            hwnd = PInvoke.CreateWindowEx(0, name, name, 0, 0, 0, 0, 0, HWND.Null, HMENU.Null, instance, null);
        }
        var mods = HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT | HOT_KEY_MODIFIERS.MOD_SHIFT | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        for (var i = 0; i < Keys.Length; i++)
        {
            if (!PInvoke.RegisterHotKey(hwnd, i + 1, mods, (uint)Keys[i].Key))
            {
                HarnessLog.Write($"hotkeys: Ctrl+Alt+Shift+{Keys[i].Key} is taken; the messages still work");
            }
        }
        Handle = (nint)hwnd.Value;
        HarnessLog.Write($"window: 0x{Handle:x}, Ctrl+Alt+Shift with F9 reveals or tucks, F8 saves a picture, F7 a snip flies in, F6 a print falls, F5 a notice, F4 a snip with the tip");
        MSG message;
        while (PInvoke.GetMessage(&message, HWND.Null, 0, 0) > 0)
        {
            PInvoke.TranslateMessage(&message);
            PInvoke.DispatchMessage(&message);
        }
    }

    public static nint Handle { get; private set; }

    public static void Quit() => PInvoke.PostQuitMessage(0);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static LRESULT WndProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (message == PInvoke.WM_HOTKEY)
            {
                var key = (int)wParam.Value - 1;
                if (key >= 0 && key < Keys.Length)
                {
                    s_handler?.Invoke(Keys[key].Command);
                }
                return default;
            }
            if (message > PInvoke.WM_APP && message <= PInvoke.WM_APP + (uint)Command.FilmClear)
            {
                s_handler?.Invoke((Command)(message - PInvoke.WM_APP));
                return default;
            }
        }
        catch (Exception e)
        {
            HarnessLog.Write($"failed: {e}");
            return default;
        }
        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }
}
