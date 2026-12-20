using Tack.Windows.Host;
using Tack.Windows.Startup;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Tests.Startup;

/// <summary>
/// A second start of Tack asks the running one to open Settings: it reaches
/// the host window named after its own copy, and never another copy's (a
/// development Tack beside the installed one). Each test runs a host window
/// of a name of its own, so no real Tack can hear it.
/// </summary>
[Collection("HostWindow")]
public sealed class SecondLaunchTests
{
    [Fact]
    public void It_reaches_the_tack_of_its_own_name()
    {
        var name = $"app.tack.board.test.{Guid.NewGuid():N}";
        using var host = new HostWindow(name);
        var heard = 0;
        host.Listen(SecondLaunch.Message, (_, _) => heard++);

        Assert.True(SecondLaunch.AskToOpenSettings(name));
        Pump(host);

        Assert.Equal(1, heard);
    }

    [Fact]
    public void It_never_reaches_another_copy_and_says_so_when_there_is_none()
    {
        var name = $"app.tack.board.test.{Guid.NewGuid():N}";
        using var host = new HostWindow(name);
        var heard = 0;
        host.Listen(SecondLaunch.Message, (_, _) => heard++);

        Assert.False(SecondLaunch.AskToOpenSettings(name + ".other"));
        Pump(host);

        Assert.Equal(0, heard);
    }

    [Fact]
    public void Its_message_is_registered_and_the_same_in_every_process() =>
        Assert.Equal(PInvoke.RegisterWindowMessage("app.tack.board.open-settings"), SecondLaunch.Message);

    /// <summary>Dispatches every message waiting for the host window, as the message loop would.</summary>
    static unsafe void Pump(HostWindow host)
    {
        MSG msg;
        while (PInvoke.PeekMessage(&msg, (HWND)host.Handle, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
        {
            PInvoke.DispatchMessage(&msg);
        }
    }
}
