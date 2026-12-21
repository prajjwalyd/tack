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

    /// <summary>
    /// The Windows App SDK's resource loader, which WinUI looks for in a way the
    /// restricted DLL search does not cover; without it no page loads. Tack.exe,
    /// in the same folder, has no UI framework and leaves them alone.
    /// </summary>
    static readonly string[] s_resourceLoader = ["MRM.dll", "Microsoft.Windows.ApplicationModel.Resources.dll"];

    [STAThread]
    static int Main(string[] args)
    {
        DllSearch.Secure(s_resourceLoader);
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
