using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Harness;

/// <summary>
/// The harness's hidden window and the thread's message loop. It hears two
/// hotkeys (Ctrl+Alt+Shift+F9 reveals or tucks, Ctrl+Alt+Shift+F8 saves a
/// picture) and the measuring scripts' messages, posted to the window whose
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
    }

    const int ToggleKey = 1;
    const int PictureKey = 2;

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
        if (!PInvoke.RegisterHotKey(hwnd, ToggleKey, mods, (uint)VIRTUAL_KEY.VK_F9) || !PInvoke.RegisterHotKey(hwnd, PictureKey, mods, (uint)VIRTUAL_KEY.VK_F8))
        {
            HarnessLog.Write("hotkeys: Ctrl+Alt+Shift+F9 or F8 is taken; the messages still work");
        }
        Handle = (nint)hwnd.Value;
        HarnessLog.Write($"window: 0x{Handle:x}, Ctrl+Alt+Shift+F9 reveals or tucks, F8 saves a picture");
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
                s_handler?.Invoke(wParam.Value == ToggleKey ? Command.Toggle : Command.Picture);
                return default;
            }
            if (message > PInvoke.WM_APP && message <= PInvoke.WM_APP + (uint)Command.Toggle)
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
