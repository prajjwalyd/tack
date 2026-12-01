using System.Buffers.Binary;
using System.Text;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Link.Tests;

public class FrameTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Messages_are_read_in_the_order_they_were_written()
    {
        using var stream = new MemoryStream();
        await LinkFrames.WriteAsync(stream, new Hello(LinkProtocol.Version, 1), Cancel);
        await LinkFrames.WriteAsync(stream, new HoldBoard(true), Cancel);
        await LinkFrames.WriteAsync(stream, new CloseSettings(), Cancel);
        stream.Position = 0;

        Assert.Equal(new Hello(LinkProtocol.Version, 1), await LinkFrames.ReadAsync(stream, Cancel));
        Assert.Equal(new HoldBoard(true), await LinkFrames.ReadAsync(stream, Cancel));
        Assert.Equal(new CloseSettings(), await LinkFrames.ReadAsync(stream, Cancel));
        Assert.Null(await LinkFrames.ReadAsync(stream, Cancel));
    }

    [Fact]
    public async Task A_message_split_across_reads_still_arrives_whole()
    {
        var frame = LinkFrames.Frame(new ShowPage("shortcuts", false, Samples.Monitor));
        using var stream = new TrickleStream(frame);

        Assert.Equal(new ShowPage("shortcuts", false, Samples.Monitor), await LinkFrames.ReadAsync(stream, Cancel));
    }

    [Fact]
    public async Task A_stream_that_ends_inside_a_message_is_not_a_clean_close()
    {
        var frame = LinkFrames.Frame(new ForgetDevice("k1"));

        await Assert.ThrowsAsync<InvalidDataException>(() => LinkFrames.ReadAsync(new MemoryStream(frame[..2]), Cancel));
        await Assert.ThrowsAsync<InvalidDataException>(() => LinkFrames.ReadAsync(new MemoryStream(frame[..^1]), Cancel));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(LinkProtocol.MaxMessageBytes + 1)]
    public async Task A_length_out_of_bounds_is_refused_before_anything_is_read(int length)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, length);

        await Assert.ThrowsAsync<InvalidDataException>(() => LinkFrames.ReadAsync(new MemoryStream(header), Cancel));
    }

    [Theory]
    [InlineData("""{"kind":"somethingNew","x":1}""")]
    [InlineData("""{"protocol":1}""")]
    [InlineData("""not json""")]
    [InlineData("""null""")]
    public async Task What_is_not_a_message_of_this_protocol_is_refused(string json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, body.Length);
        body.CopyTo(frame, 4);

        await Assert.ThrowsAsync<InvalidDataException>(() => LinkFrames.ReadAsync(new MemoryStream(frame), Cancel));
    }
}
