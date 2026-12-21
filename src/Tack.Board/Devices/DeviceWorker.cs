using System.Diagnostics;
using Tack.Core.Diagnostics;
using Tack.Core.Threading;
using Windows.Win32;
using Windows.Win32.System.Com;

namespace Tack.Board.Devices;

/// <summary>
/// Makes the devices and decodes the board's pictures on a thread of its own,
/// so the board can come down at once with its frame and blank cards. The
/// result goes back to the UI thread with the generation it was made for;
/// the thread ends there.
/// </summary>
static unsafe class DeviceWorker
{
    /// <summary>A worker for <paramref name="generation"/>; <paramref name="done"/> runs on the UI thread with the kit, or the failure.</summary>
    public static void Start(int generation, WorkOrder order, IUiQueue ui, Action<int, DeviceKit?, Exception?> done)
    {
        var thread = new Thread(() => Run(generation, order, ui, done)) { IsBackground = true, Name = "board devices" };
        thread.Start();
    }

    static void Run(int generation, WorkOrder order, IUiQueue ui, Action<int, DeviceKit?, Exception?> done)
    {
        DeviceKit? kit = null;
        try
        {
            PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).ThrowOnFailure();
            var started = Stopwatch.GetTimestamp();
            kit = new DeviceKit(GraphicsDevices.Make());
            var made = Stopwatch.GetTimestamp();
            Decode(kit, order);
            kit.Ms = (Stopwatch.GetElapsedTime(started, made).TotalMilliseconds, Stopwatch.GetElapsedTime(made).TotalMilliseconds);
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: the devices could not be made: {e.Message}");
            kit?.Dispose();
            ui.Post(() => done(generation, null, e));
            return;
        }
        var handed = kit;
        if (!ui.Post(() => done(generation, handed, null)))
        {
            handed.Dispose();
        }
    }

    static void Decode(DeviceKit kit, WorkOrder order)
    {
        var wic = kit.Devices.Imaging;
        foreach (var file in order.ArtFiles.Distinct())
        {
            try
            {
                kit.Art[file] = Wic.File(wic, file);
            }
            catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException)
            {
                // Missing art draws nothing; the board still comes down.
                DevTrace.Write($"board: {Path.GetFileName(file)} could not be read: {e.Message}");
            }
        }
        foreach (var photo in order.Photos)
        {
            try
            {
                kit.Photos[photo.Key] = Wic.Bytes(wic, photo.Jpeg, photo.Width, photo.Height);
            }
            catch (System.Runtime.InteropServices.COMException e)
            {
                DevTrace.Write($"board: a thumbnail could not be decoded: {e.Message}");
            }
        }
    }
}
