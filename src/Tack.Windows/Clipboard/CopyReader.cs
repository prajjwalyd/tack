using System.Threading.Channels;
using Tack.Core.Diagnostics;

namespace Tack.Windows.Clipboard;

/// <summary>One opt-in session. Only the latest pending copy can still be on the clipboard.</summary>
sealed class CopyReader
{
    readonly Channel<uint> _pending = Channel.CreateBounded<uint>(new BoundedChannelOptions(1)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.DropOldest,
    });
    volatile bool _stopped;
    uint? _last;

    public void Add(uint sequence)
    {
        if (sequence != _last)
        {
            _last = sequence;
            _pending.Writer.TryWrite(sequence);
        }
    }

    public void Stop()
    {
        _stopped = true;
        _pending.Writer.TryComplete();
    }

    public async Task RunAsync(Func<uint, Func<bool>, Task<ClipboardContent>> read, Func<uint> current,
        Func<ClipboardContent, Task> pin)
    {
        await foreach (var sequence in _pending.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                if (_stopped || current() != sequence)
                {
                    continue;
                }
                var copy = await read(sequence, () => !_stopped).ConfigureAwait(false);
                if (!_stopped && current() == sequence && copy is ClipboardContent.TextContent or ClipboardContent.PictureContent)
                {
                    await pin(copy).ConfigureAwait(false);
                }
            }
            catch (Exception e)
            {
                // A failed copy must not stop the next one or put clipboard data in the trace.
                DevTrace.Write($"clipboard copy failed: {e.GetType().Name}");
            }
        }
    }
}
