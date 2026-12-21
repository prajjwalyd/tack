using System.Runtime.InteropServices;
using Tack.Core.Pinboard.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;
using Windows.Win32.UI.Shell;

namespace Tack.Board.Input;

/// <summary>
/// Reads what an OLE drag carries onto the board: by kind only while it is
/// carried (its data is the source's until the drop), then at the drop its
/// files and folders (paths, from the shell's file list), a link list
/// (<c>UniformResourceLocatorW</c>) and text, as the XAML board's drop reader
/// reads them from WinRT. Files with no place on disk (an attachment dragged
/// out of a mail app) come as virtual files (<see cref="VirtualFiles"/>), as
/// WinRT hands them to XAML: their pictures are read whole at the drop.
/// Nothing is ever fetched from the web.
/// </summary>
static unsafe class DropData
{
    const ushort FileList = 15; // CF_HDROP
    const ushort Text = 13; // CF_UNICODETEXT

    static ushort s_link;

    static ushort Link => s_link != 0 ? s_link : s_link = (ushort)PInvoke.RegisterClipboardFormat("UniformResourceLocatorW");

    /// <summary>Whether a drag carrying <paramref name="data"/> could be pinned: files, a link or text.</summary>
    public static bool Pinnable(nint data) =>
        DropRules.Pinnable(Has(data, FileList) || VirtualFiles.Carried(data), Has(data, Link), Has(data, Text));

    /// <summary>The plan for a drop of <paramref name="data"/>, and the contents of the virtual pictures it pins.</summary>
    public static (DropPlan Plan, IReadOnlyDictionary<DroppedFile, byte[]> Contents) Read(nint data)
    {
        var files = Files(data);
        var contents = new Dictionary<DroppedFile, byte[]>(ReferenceEqualityComparer.Instance);
        if (files.Count == 0)
        {
            files = VirtualFiles.Read(data, contents);
        }
        var links = files.Count == 0 ? String(data, Link) : null;
        var text = files.Count == 0 && DropRules.FirstAddress(links) is null ? String(data, Text) : null;
        return (DropRules.Plan(files, links, text), contents);
    }

    internal static bool Has(nint data, ushort format)
    {
        var request = Format(format);
        return ((IDataObject*)data)->QueryGetData(&request).Value == 0;
    }

    /// <summary>The dropped files and folders, sized past nothing more than the cap needs.</summary>
    static List<DroppedFile> Files(nint data)
    {
        var files = new List<DroppedFile>();
        foreach (var path in Paths(data))
        {
            var folder = Directory.Exists(path);
            // Past the cap only the count matters: no need to ask each one's size.
            var size = folder || files.Count >= DropRules.MaxItems ? 0 : Length(path);
            files.Add(new DroppedFile(Path.GetFileName(path.TrimEnd('\\')), null, size, path, folder));
        }
        return files;
    }

    static List<string> Paths(nint data)
    {
        var paths = new List<string>();
        if (!Get(data, FileList, out var medium))
        {
            return paths;
        }
        try
        {
            var drop = (HDROP)(nint)medium.u.hGlobal.Value;
            var count = PInvoke.DragQueryFile(drop, uint.MaxValue, null, 0);
            for (uint i = 0; i < count; i++)
            {
                var length = PInvoke.DragQueryFile(drop, i, null, 0);
                var buffer = new char[length + 1];
                fixed (char* chars = buffer)
                {
                    PInvoke.DragQueryFile(drop, i, chars, length + 1);
                }
                paths.Add(new string(buffer, 0, (int)length));
            }
        }
        finally
        {
            PInvoke.ReleaseStgMedium(&medium);
        }
        return paths;
    }

    /// <summary>A text format's string, to its first null; null if the drag has none.</summary>
    static string? String(nint data, ushort format)
    {
        if (!Get(data, format, out var medium))
        {
            return null;
        }
        try
        {
            var global = medium.u.hGlobal;
            var chars = (char*)PInvoke.GlobalLock(global);
            if (chars == null)
            {
                return null;
            }
            try
            {
                var most = (int)(PInvoke.GlobalSize(global) / sizeof(char));
                var length = new ReadOnlySpan<char>(chars, most).IndexOf('\0');
                return new string(chars, 0, length < 0 ? most : length);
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
    }

    static bool Get(nint data, ushort format, out STGMEDIUM medium)
    {
        var request = Format(format);
        medium = default;
        STGMEDIUM got;
        try
        {
            ((IDataObject*)data)->GetData(&request, &got);
        }
        catch (COMException)
        {
            return false;
        }
        if (got.tymed != TYMED.TYMED_HGLOBAL)
        {
            PInvoke.ReleaseStgMedium(&got);
            return false;
        }
        medium = got;
        return true;
    }

    static FORMATETC Format(ushort format) => new()
    {
        cfFormat = format,
        dwAspect = (uint)DVASPECT.DVASPECT_CONTENT,
        lindex = -1,
        tymed = (uint)TYMED.TYMED_HGLOBAL,
    };

    static long Length(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
