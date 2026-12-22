using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Tack.Core.Settings;
using Windows.ApplicationModel;

namespace Tack.Windows.Startup;

/// <summary>
/// Start with Windows for the Store build: the package's startup task, since
/// Windows ignores a packaged app's Run value. The person can turn the task
/// off in Windows Settings, and a policy can; Tack may not turn it back on
/// then, and Settings says so. The task is asked on the thread pool, so
/// nothing it does waits on the UI thread's apartment.
/// </summary>
public sealed class PackagedAutostart : IAutostart
{
    /// <summary>The startup task's id in installer/msix/Package.appxmanifest.</summary>
    const string TaskId = "TackStartup";

    public bool Enabled => State() is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;

    public AutostartBlock Block => State() switch
    {
        StartupTaskState.DisabledByUser => AutostartBlock.User,
        StartupTaskState.DisabledByPolicy => AutostartBlock.Policy,
        _ => AutostartBlock.None,
    };

    /// <summary>
    /// Asks Windows to enable or disable the task. A task the person or a
    /// policy turned off stays off; the state read afterwards says why.
    /// </summary>
    public Task SetAsync(bool on) => Task.Run(async () =>
    {
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            if (on)
            {
                // Outside the trace call, which a release build leaves out with its argument.
                var answer = await task.RequestEnableAsync();
                DevTrace.Write($"autostart: the startup task is {answer}");
            }
            else
            {
                task.Disable();
            }
        }
        catch (Exception e) when (IsTaskError(e))
        {
            DevTrace.Write($"autostart: cannot change the startup task: {e.Message}");
        }
    });

    /// <summary>The task starts the package's own Tack.exe wherever Windows keeps it: nothing to follow.</summary>
    public void Refresh()
    {
    }

    /// <summary>The task's state now, read each time: the person can change it in Windows Settings while Tack runs.</summary>
    static StartupTaskState State()
    {
        try
        {
            return Task.Run(async () => (await StartupTask.GetAsync(TaskId)).State).GetAwaiter().GetResult();
        }
        catch (Exception e) when (IsTaskError(e))
        {
            DevTrace.Write($"autostart: cannot read the startup task: {e.Message}");
            return StartupTaskState.Disabled;
        }
    }

    /// <summary>What a WinRT call's failure arrives as: a missing task or package, or a refusal.</summary>
    static bool IsTaskError(Exception e) =>
        e is COMException or ArgumentException or UnauthorizedAccessException or InvalidOperationException;
}
