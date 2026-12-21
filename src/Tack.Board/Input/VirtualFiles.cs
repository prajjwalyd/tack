using System.Runtime.InteropServices;
using Tack.Core.Captures;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Input;
using Windows.Win32;
using Windows.Win32.System.Com;

namespace Tack.Board.Input;

/// <summary>
/// Files a drag carries with no place on disk, as the shell's virtual files
/// (an attachment dragged out of Outlook, a file inside a zip): their names,
/// sizes and kinds from <c>FileGroupDescriptorW</c>, and, for the pictures the
/// board pins, their contents from <c>FileContents</c>, read at the drop while
/// the source still holds them. As WinRT hands them to the XAML board, they
/// have no path: a picture is pinned from its bytes, anything else cannot be.
/// </summary>
static unsafe class VirtualFiles
{
    /// <summary>One FILEDESCRIPTORW: its flags, attributes and size, and its name at 72, 260 characters at most.</summary>
    const int Descriptor = 592;
    const int NameAt = 72;
    const int NameChars = 260;
    const uint FolderAttribute = 0x10;

    static ushort s_descriptor;
    static ushort s_contents;

    static ushort DescriptorFormat => s_descriptor != 0 ? s_descriptor : s_descriptor = (ushort)PInvoke.RegisterClipboardFormat("FileGroupDescriptorW");

    static ushort ContentsFormat => s_contents != 0 ? s_contents : s_contents = (ushort)PInvoke.RegisterClipboardFormat("FileContents");

    /// <summary>Whether the drag carries virtual files.</summary>
    public static bool Carried(nint data) => DropData.Has(data, DescriptorFormat);

    /// <summary>The virtual files dropped, each picture's bytes put in <paramref name="contents"/>.</summary>
    public static List<DroppedFile> Read(nint data, Dictionary<DroppedFile, byte[]> contents)
    {
        var files = new List<DroppedFile>();
        foreach (var (name, size, folder) in Descriptors(data))
        {
            var file = new DroppedFile(name, null, size, null, folder);
            var index = files.Count;
            files.Add(file);
            if (index < DropRules.MaxItems && DropRules.IsImage(file) && !DroppedImage.TooLarge(size) && Contents(data, index) is { } bytes)
            {
                contents[file] = bytes;
            }
        }
        return files;
    }

    static List<(string Name, long Size, bool Folder)> Descriptors(nint data)
    {
        var found = new List<(string, long, bool)>();
        var request = Format(DescriptorFormat, -1, TYMED.TYMED_HGLOBAL);
        STGMEDIUM medium;
        try
        {
            ((IDataObject*)data)->GetData(&request, &medium);
        }
        catch (COMException)
        {
            return found;
        }
        try
        {
            // A source may answer in another medium than the one asked for.
            if (medium.tymed != TYMED.TYMED_HGLOBAL)
            {
                return found;
            }
            var global = medium.u.hGlobal;
            var bytes = (byte*)PInvoke.GlobalLock(global);
            if (bytes == null)
            {
                return found;
            }
            try
            {
                var most = (long)PInvoke.GlobalSize(global);
                var count = *(uint*)bytes;
                for (var i = 0; i < count && 4 + (i + 1) * (long)Descriptor <= most; i++)
                {
                    var one = bytes + 4 + i * Descriptor;
                    var size = ((long)*(uint*)(one + 64) << 32) | *(uint*)(one + 68);
                    // Cut at the first NUL, never past the field: a source need not end the name.
                    var field = new ReadOnlySpan<char>(one + NameAt, NameChars);
                    var end = field.IndexOf('\0');
                    var name = new string(end < 0 ? field : field[..end]);
                    found.Add((Path.GetFileName(name), size, (*(uint*)(one + 36) & FolderAttribute) != 0));
                }
            }
            finally
            {
                PInvoke.GlobalUnlock(global);
            }
        }
        finally
        {
            PInvoke.ReleaseStgMedium(&medium);
        }
        return found;
    }

    /// <summary>The <paramref name="index"/>th virtual file's bytes, whole, at most 40 MB; null if they cannot be read.</summary>
    static byte[]? Contents(nint data, int index)
    {
        var request = Format(ContentsFormat, index, TYMED.TYMED_ISTREAM | TYMED.TYMED_HGLOBAL);
        STGMEDIUM medium;
        try
        {
            ((IDataObject*)data)->GetData(&request, &medium);
        }
        catch (COMException e)
        {
            DevTrace.Write($"board: a dropped file's contents could not be read: {e.Message}");
            return null;
        }
        try
        {
            return medium.tymed switch
            {
                TYMED.TYMED_ISTREAM => FromStream(medium.u.pstm),
                TYMED.TYMED_HGLOBAL => FromGlobal(medium.u.hGlobal),
                _ => null,
            };
        }
        finally
        {
            PInvoke.ReleaseStgMedium(&medium);
        }
    }

    static byte[]? FromStream(IStream* stream)
    {
        using var bytes = new MemoryStream();
        var chunk = new byte[64 * 1024];
        fixed (byte* buffer = chunk)
        {
            while (true)
            {
                uint read = 0;
                var hr = ((ISequentialStream*)stream)->Read(buffer, (uint)chunk.Length, &read);
                if (hr.Failed)
                {
                    return null;
                }
                if (read == 0)
                {
                    break;
                }
                bytes.Write(chunk, 0, (int)read);
                if (DroppedImage.TooLarge(bytes.Length))
                {
                    return null;
                }
            }
        }
        return bytes.ToArray();
    }

    static byte[]? FromGlobal(global::Windows.Win32.Foundation.HGLOBAL global)
    {
        var size = (long)PInvoke.GlobalSize(global);
        if (DroppedImage.TooLarge(size))
        {
            return null;
        }
        var bytes = (byte*)PInvoke.GlobalLock(global);
        if (bytes == null)
        {
            return null;
        }
        try
        {
            return new ReadOnlySpan<byte>(bytes, (int)size).ToArray();
        }
        finally
        {
            PInvoke.GlobalUnlock(global);
        }
    }

    static FORMATETC Format(ushort format, int index, TYMED tymed) => new()
    {
        cfFormat = format,
        dwAspect = (uint)DVASPECT.DVASPECT_CONTENT,
        lindex = index,
        tymed = (uint)tymed,
    };
}
