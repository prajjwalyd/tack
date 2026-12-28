using System.Runtime.InteropServices;
using Tack.Core;
using Tack.Core.Diagnostics;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace Tack.Windows.Startup;

/// <summary>
/// Whether the person started this Tack (from Start, the desktop, the exe or
/// the installer's last page), rather than Windows at sign-in or an update.
/// Those pass <see cref="QuietStart.Argument"/>; the Store build's startup task
/// cannot, so there Windows is asked why it started Tack, and an answer that is
/// not a plain launch, or none, counts as not by hand: Settings missing once
/// is better than Settings at every sign-in.
/// </summary>
public static class StartedByHand
{
    public static bool Is(IEnumerable<string> args) => !QuietStart.Asked(args) && (!TackPackage.Packaged || Launched());

    static bool Launched()
    {
        try
        {
            return AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.Launch;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException)
        {
            DevTrace.Write($"cannot tell why Tack was started: {e.Message}");
            return false;
        }
    }
}
