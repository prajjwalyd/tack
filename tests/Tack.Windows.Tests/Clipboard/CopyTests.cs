using Tack.Windows.Clipboard;
using Tack.Windows.Imaging;
using Windows.ApplicationModel.DataTransfer;

namespace Tack.Windows.Tests.Clipboard;

/// <summary>Use local packages so the tests leave the person's clipboard alone.</summary>
public class CopyTests
{
    [Fact]
    public async Task Copy_image_prefers_the_picture_to_the_web_address()
    {
        var picture = Samples.Picture(128);
        var png = await PictureEncoder.PngAsync(picture);
        var package = new DataPackage();
        package.SetText("https://example.org/photo.png");
        package.SetData(ClipboardFormats.Png, new MemoryStream(png).AsRandomAccessStream());
        var copy = await ReadAsync(package);
        Samples.AssertSame(picture, Assert.IsType<ClipboardContent.PictureContent>(copy).Picture);
    }

    [Fact]
    public async Task A_broken_image_does_not_pin_the_fallback_address()
    {
        var package = new DataPackage();
        package.SetText("https://example.org/photo.png");
        package.SetData(ClipboardFormats.Png, new MemoryStream(new byte[4]).AsRandomAccessStream());
        Assert.Equal(ClipboardContent.Empty, await ReadAsync(package));
    }

    [Theory]
    [InlineData("A note")]
    [InlineData("https://example.org")]
    public async Task A_copy_can_be_text_or_a_link(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Assert.Equal(new ClipboardContent.TextContent(text), await ReadAsync(package));
    }

    [Theory]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing")]
    [InlineData("Clipboard Viewer Ignore")]
    [InlineData("CanIncludeInClipboardHistory")]
    [InlineData(ClipboardFormats.FromTack)]
    public async Task Private_and_own_copies_are_ignored(string marker)
    {
        var package = new DataPackage();
        package.SetText("do not pin");
        package.SetData(marker, new MemoryStream(new byte[4]).AsRandomAccessStream());
        Assert.Equal(ClipboardContent.Empty, await ReadAsync(package));
    }

    [Fact]
    public async Task Blank_text_is_ignored()
    {
        var package = new DataPackage();
        package.SetText(" \r\n ");
        Assert.Equal(ClipboardContent.Empty, await ReadAsync(package));
    }

    static Task<ClipboardContent> ReadAsync(DataPackage package) =>
        ClipboardThread.RunAsync(() => ClipboardView.ReadCopy(package.GetView()));
}
