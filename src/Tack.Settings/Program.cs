using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Tack.Core;
using Tack.Link;
using Tack.Windows.Startup;

namespace Tack.Settings;

/// <summary>
/// Settings' entry point. DLL loading is locked down and another Settings of
/// the same Tack is checked for before any UI starts: there is one Settings
/// window per Tack, and Tack shows the open one when asked again.
/// </summary>
static class Program
{
    /// <summary>A Settings that was just closed may still be on its way out; it lets go within this.</summary>
    static readonly TimeSpan s_outgoingWait = TimeSpan.FromSeconds(3);

    [STAThread]
    static int Main(string[] args)
    {
        DllSearch.Secure();
        var identity = AppIdentity.For(SettingsBuild.IsDevelopment).Instance(DevInstance.Name);
        using var instance = SingleInstance.TryClaim(identity.SettingsMutexName, s_outgoingWait);
        if (instance is null)
        {
            return 0;
        }
        var launch = SettingsLaunch.Parse(args);

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(started =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App(identity, launch.Page, launch.Quietly);
        });
        return 0;
    }
}
