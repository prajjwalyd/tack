using Tack.Windows.Clipboard;
using Tack.Windows.Imaging;
using Windows.ApplicationModel.DataTransfer;

namespace Tack.Windows.Tests.Clipboard;

/// <summary>Local packages leave the person's clipboard alone.</summary>
public class CopyTests
{
    [Fact]
    public async Task A_browser_image_can_have_a_web_address_too()
    {
        var picture = Samples.Picture(128);
        var png = await PictureEncoder.PngAsync(picture);
        var package = new DataPackage();
        package.SetText("https://example.org/photo.png");
        package.SetData(ClipboardFormats.Png, new MemoryStream(png).AsRandomAccessStream());
        var copy = await ClipboardThread.RunAsync(() =>
        {
            var view = package.GetView();
            Assert.Null(ClipboardView.SkipPicture(view, copied: true));
            return ClipboardView.Picture(view);
        });
        Assert.NotNull(copy);
        Samples.AssertSame(picture, await copy.DecodeAsync());
    }

    [Theory]
    [InlineData("Biff12")]
    [InlineData("Biff8")]
    [InlineData("Biff5")]
    [InlineData("XML Spreadsheet")]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing")]
    [InlineData("Clipboard Viewer Ignore")]
    [InlineData("CanIncludeInClipboardHistory")]
    [InlineData(ClipboardFormats.FromTack)]
    public async Task Spreadsheet_private_and_own_pictures_are_ignored(string marker)
    {
        var package = new DataPackage();
        package.SetText("Name\tMarks");
        var png = await PictureEncoder.PngAsync(Samples.Picture(255));
        package.SetData(ClipboardFormats.Png, new MemoryStream(png).AsRandomAccessStream());
        package.SetData(marker, new MemoryStream(new byte[4]).AsRandomAccessStream());
        Assert.NotNull(await ClipboardThread.RunAsync(() => ClipboardView.SkipPicture(package.GetView(), copied: true)));
    }
}
