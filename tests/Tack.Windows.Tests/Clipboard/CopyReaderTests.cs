using Tack.Windows.Clipboard;

namespace Tack.Windows.Tests.Clipboard;

public class CopyReaderTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Turning_off_or_replacing_a_copy_during_a_read_discards_it(bool turnOff)
    {
        var reader = new CopyReader();
        uint sequence = 1;
        var pinned = new List<ClipboardContent>();
        reader.Add(sequence);
        var run = reader.RunAsync((_, _) =>
        {
            if (turnOff)
            {
                reader.Stop();
            }
            else
            {
                sequence++;
            }
            return Task.FromResult<ClipboardContent>(new ClipboardContent.TextContent("old"));
        }, () => sequence, copy =>
        {
            pinned.Add(copy);
            return Task.CompletedTask;
        });
        reader.Stop();
        await run;
        Assert.Empty(pinned);
    }

    [Fact]
    public async Task A_failed_read_does_not_stop_the_next_copy_and_repeated_notifications_pin_once()
    {
        var reader = new CopyReader();
        uint sequence = 1;
        var read = new List<uint>();
        var pinned = new List<ClipboardContent>();
        reader.Add(sequence);
        var run = reader.RunAsync((number, _) =>
        {
            read.Add(number);
            if (number == 1)
            {
                reader.Add(++sequence);
                reader.Add(sequence);
                throw new IOException();
            }
            return Task.FromResult<ClipboardContent>(new ClipboardContent.TextContent("new"));
        }, () => sequence, copy =>
        {
            pinned.Add(copy);
            reader.Stop();
            return Task.CompletedTask;
        });
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal([1u, 2u], read);
        Assert.Equal(new ClipboardContent.TextContent("new"), Assert.Single(pinned));
    }
}
