using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Tack.Windows.Tests.Clipboard;

/// <summary>
/// A file goes on the clipboard as storage items: the package is made here
/// and never put on the clipboard, so the test only checks that WinRT is
/// handed the array it can take, as Tack hands it.
/// </summary>
public class StorageItemsTests
{
    [Fact]
    public async Task A_file_can_be_handed_to_a_data_package()
    {
        using var scratch = new Scratch("storage-items");
        IStorageItem file = await StorageFile.GetFileFromPathAsync(scratch.SmallFile("a.csv"));
        IStorageItem[] items = [file];
        var package = new DataPackage();
        package.SetStorageItems(items, readOnly: false);
        Assert.True(package.GetView().Contains(StandardDataFormats.StorageItems));
    }
}
