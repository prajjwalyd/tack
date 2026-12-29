using Tack.Core;
using Tack.Core.Diagnostics;
using Tack.Core.Storage;
using Tack.Services;
using Tack.Windows.Host;
using Tack.Windows.Startup;

namespace Tack;

/// <summary>
/// Tack's entry point. DLL loading is locked down and another running Tack is
/// checked for before anything else starts, so a second launch costs next to
/// nothing: it only asks the running Tack to open Settings. Then the UI thread, a single-threaded COM apartment, runs Tack's
/// own message loop (<see cref="MessageLoop"/>) until Tack quits.
/// </summary>
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        DllSearch.Secure();
        // Started inside another app's MSIX container: run as a normal app instead.
        if (PackageContainer.HostPackage() is { } host && PackageContainer.RelaunchOutside(host))
        {
            return 0;
        }
        var identity = AppIdentity.For(BuildInfo.IsDevelopment).Instance(DevInstance.Name);
        using var instance = SingleInstance.TryClaim(identity.MutexName);
        var byHand = StartedByHand.Is(args);
        if (instance is null)
        {
            if (!byHand)
            {
                return 0;
            }
            // Started again while running: the running Tack opens Settings, in front, and this one leaves.
            var asked = SecondLaunch.AskToOpenSettings(identity.WindowName);
            DevTrace.Write(asked ? "another Tack is running; it opens Settings" : "another Tack is running; this one leaves");
            return 0;
        }
        // Packaged, a print opened in another app or dragged out must name a file
        // that app can see, not one in AppData only this package sees.
        var paths = TackPackage.LocalCache is { } cache
            ? TackPaths.InPackage(cache)
            : TackPaths.Resolve(Environment.GetEnvironmentVariable, BuildInfo.IsDevelopment);
        DevTrace.Write($"data in {paths.Roaming} and {paths.Local}");

        new Resident(identity, paths, byHand).Start();
        return MessageLoop.Run();
    }
}
