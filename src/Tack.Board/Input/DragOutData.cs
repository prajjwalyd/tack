using Tack.Board.Devices;
using Tack.Board.Interop;
using Tack.Core.Diagnostics;
using Tack.Core.Prints;
using Tack.Core.Thumbnails;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Com;
using Windows.Win32.System.Memory;
using Windows.Win32.System.Ole;
using Windows.Win32.UI.Shell;

namespace Tack.Board.Input;

/// <summary>
/// What a print dragged out carries, and the drag itself: the shell's own
/// data object for its file or folder (what Explorer drags: the file list,
/// the shell's item list, its contents for apps that want them), a note's
/// text or link as text too, and the thumbnail as the drag's picture, filling
/// a <see cref="Side"/> px box and held by its centre, as in Tack 0.2; a
/// note's card is held where it was grabbed, as XAML held it. The shell's own
/// drag source runs the drag loop.
/// </summary>
static unsafe class DragOutData
{
    /// <summary>The box the picture fills, physical px.</summary>
    const int Side = 160;

    /// <summary>The effects an Explorer drag offers: Chromium pages that set no drop effect take copy only when all three are offered.</summary>
    const DROPEFFECT Allowed = DROPEFFECT.DROPEFFECT_COPY | DROPEFFECT.DROPEFFECT_MOVE | DROPEFFECT.DROPEFFECT_LINK;

    static readonly Guid DataObjectHandler = new("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4");

    /// <summary>
    /// Drags <paramref name="path"/> (the print's file) out from <paramref name="window"/>
    /// until it is dropped or given up; the effect. A <paramref name="card"/> is
    /// held at <paramref name="held"/>, its own px.
    /// </summary>
    public static uint Drag(nint window, string path, Print print, GraphicsDevices? devices, Decoded? card, (int X, int Y) held)
    {
        IShellItem* item = null;
        IDataObject* data = null;
        try
        {
            var itemIid = IShellItem.IID_Guid;
            fixed (char* chars = path)
            {
                Native.Check(PInvoke.SHCreateItemFromParsingName(chars, null, &itemIid, (void**)&item).Value);
            }
            var handler = DataObjectHandler;
            var dataIid = IDataObject.IID_Guid;
            item->BindToHandler(null, &handler, &dataIid, (void**)&data);
            if (print.Note is { } note)
            {
                SetText(data, note.Link ?? note.Text);
            }
            if (card is not null)
            {
                Picture(data, card, held);
            }
            else if (print.Thumb is { } thumb && devices is not null)
            {
                Thumbnail(data, thumb, devices);
            }
            // A pinned file or folder is the user's own where it is: a drop only ever copies it, never moves it away.
            var allowed = print.IsFile ? DROPEFFECT.DROPEFFECT_COPY : Allowed;
            DROPEFFECT effect;
            PInvoke.SHDoDragDrop((HWND)window, data, null, allowed, &effect);
            return (uint)effect;
        }
        finally
        {
            Native.Clear(ref data);
            Native.Clear(ref item);
        }
    }

    /// <summary>Adds <paramref name="text"/> to the drag as Unicode text, for apps that take text and not files.</summary>
    static void SetText(IDataObject* data, string text)
    {
        var bytes = (nuint)((text.Length + 1) * sizeof(char));
        var global = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, bytes);
        var into = (char*)PInvoke.GlobalLock(global);
        text.AsSpan().CopyTo(new Span<char>(into, text.Length));
        into[text.Length] = '\0';
        PInvoke.GlobalUnlock(global);
        var format = new FORMATETC { cfFormat = 13, dwAspect = (uint)DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = (uint)TYMED.TYMED_HGLOBAL };
        var medium = new STGMEDIUM { tymed = TYMED.TYMED_HGLOBAL };
        medium.u.hGlobal = global;
        try
        {
            data->SetData(&format, &medium, true);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            PInvoke.GlobalFree(global);
        }
    }

    /// <summary>The thumbnail, filling the <see cref="Side"/> px box; a drag without its picture if it cannot be read.</summary>
    static void Thumbnail(IDataObject* data, Thumb thumb, GraphicsDevices devices)
    {
        try
        {
            var (w, h) = Fit(thumb);
            using var picture = Wic.Bytes(devices.Imaging, thumb.Jpeg, w, h);
            Picture(data, picture, (picture.Width / 2, picture.Height / 2));
        }
        catch (System.Runtime.InteropServices.COMException e)
        {
            DevTrace.Write($"drag: no picture for the drag: {e.Message}");
        }
    }

    /// <summary>The thumbnail's size filling the <see cref="Side"/> px box.</summary>
    static (int W, int H) Fit(Thumb thumb) => thumb.Width >= thumb.Height
        ? (Side, Math.Max(1, (int)Math.Round(Side * (double)thumb.Height / Math.Max(1, thumb.Width))))
        : (Math.Max(1, (int)Math.Round(Side * (double)thumb.Width / Math.Max(1, thumb.Height))), Side);

    /// <summary><paramref name="picture"/> under the pointer while it is dragged, held at <paramref name="held"/> (kept on it).</summary>
    static void Picture(IDataObject* data, Decoded picture, (int X, int Y) held)
    {
        IDragSourceHelper* helper = null;
        HBITMAP bitmap = default;
        try
        {
            var (w, h) = (picture.Width, picture.Height);
            bitmap = Bitmap(picture);
            var clsid = PInvoke.CLSID_DragDropHelper;
            var iid = IDragSourceHelper.IID_Guid;
            Native.Check(PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, (void**)&helper).Value);
            var image = new SHDRAGIMAGE
            {
                sizeDragImage = new SIZE(w, h),
                ptOffset = new System.Drawing.Point(Math.Clamp(held.X, 0, w - 1), Math.Clamp(held.Y, 0, h - 1)),
                hbmpDragImage = bitmap,
                crColorKey = (COLORREF)0xFFFFFFFF,
            };
            // The helper owns the bitmap once it took it.
            helper->InitializeFromBitmap(&image, data);
            bitmap = default;
        }
        catch (Exception e)
        {
            DevTrace.Write($"drag: no picture for the drag: {e.Message}");
        }
        finally
        {
            if (!bitmap.IsNull)
            {
                PInvoke.DeleteObject((HGDIOBJ)(nint)bitmap.Value);
            }
            Native.Clear(ref helper);
        }
    }

    /// <summary>A top-down 32-bit bitmap of <paramref name="picture"/>'s premultiplied pixels.</summary>
    static HBITMAP Bitmap(Decoded picture)
    {
        var (w, h) = (picture.Width, picture.Height);
        var info = new BITMAPINFO();
        info.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = w;
        info.bmiHeader.biHeight = -h;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        void* bits;
        var bitmap = PInvoke.CreateDIBSection(HDC.Null, &info, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        if (bitmap.IsNull)
        {
            throw new InvalidOperationException("no bitmap for the drag picture");
        }
        var stride = (uint)(w * 4);
        picture.Source->CopyPixels(null, stride, stride * (uint)h, (byte*)bits);
        return bitmap;
    }
}
