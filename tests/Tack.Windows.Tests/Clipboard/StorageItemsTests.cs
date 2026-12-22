using Tack.Windows.Clipboard;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Tack.Windows.Tests.Clipboard;

/// <summary>
/// A file goes on the clipboard as storage items: the package is made here
/// and never put on the clipboard. The tests run without dynamic code, as
/// Tack.exe does, so CsWinRT has no fallback for a COM wrapper the
/// generator did not make.
/// </summary>
public class StorageItemsTests
{
    [Fact]
    public async Task A_file_can_be_handed_to_a_data_package()
    {
        using var scratch = new Scratch("storage-items");
        var path = scratch.SmallFile("a.csv");
        var package = new DataPackage();
        ClipboardWriter.SetFile(package, await StorageFile.GetFileFromPathAsync(path));
        Assert.Equal(Untaken.Excluded, ClipboardView.SkipPicture(package.GetView(), copied: true));
        var items = await package.GetView().GetStorageItemsAsync();
        Assert.Equal(path, Assert.Single(items).Path);
    }
}
