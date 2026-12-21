using Tack.Board.Interop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Imaging;

namespace Tack.Board.Devices;

/// <summary>
/// Decoding with Windows Imaging: a PNG of the board's art, or a print's
/// JPEG thumbnail at the size it is drawn, into memory as premultiplied BGRA.
/// Safe on any thread with COM; the factory is free-threaded.
/// </summary>
static unsafe class Wic
{
    /// <summary>The picture in <paramref name="path"/>, at its own size. Throws if it cannot be read.</summary>
    public static Decoded File(IWICImagingFactory* wic, string path)
    {
        IWICBitmapDecoder* decoder;
        fixed (char* p = path)
        {
            decoder = wic->CreateDecoderFromFilename(p, null, GENERIC_ACCESS_RIGHTS.GENERIC_READ, WICDecodeOptions.WICDecodeMetadataCacheOnDemand);
        }
        return FirstFrame(wic, decoder, 0, 0);
    }

    /// <summary>
    /// The picture in <paramref name="bytes"/>, scaled to <paramref name="width"/>
    /// by <paramref name="height"/> pixels (0 keeps its own size; a height of 0
    /// alone keeps its shape, and it is then never made larger). Throws if it cannot be read.
    /// </summary>
    public static Decoded Bytes(IWICImagingFactory* wic, byte[] bytes, int width, int height)
    {
        IWICStream* stream;
        wic->CreateStream(&stream);
        try
        {
            fixed (byte* data = bytes)
            {
                // The stream reads straight from the array, so it is decoded while the array is pinned.
                stream->InitializeFromMemory(data, (uint)bytes.Length);
                var decoder = wic->CreateDecoderFromStream((global::Windows.Win32.System.Com.IStream*)stream, null, WICDecodeOptions.WICDecodeMetadataCacheOnDemand);
                return FirstFrame(wic, decoder, width, height);
            }
        }
        finally
        {
            Native.Release(stream);
        }
    }

    static Decoded FirstFrame(IWICImagingFactory* wic, IWICBitmapDecoder* decoder, int width, int height)
    {
        IWICBitmapFrameDecode* frame = null;
        IWICBitmapScaler* scaler = null;
        IWICFormatConverter* converter = null;
        try
        {
            decoder->GetFrame(0, &frame);
            var source = (IWICBitmapSource*)frame;
            uint w, h;
            source->GetSize(&w, &h);
            if (width > 0 && height <= 0)
            {
                (width, height) = width >= w ? (0, 0) : (width, Math.Max(1, (int)Math.Round(h * (double)width / w)));
            }
            if (width > 0 && height > 0 && (width != w || height != h))
            {
                wic->CreateBitmapScaler(&scaler);
                scaler->Initialize(source, (uint)width, (uint)height, WICBitmapInterpolationMode.WICBitmapInterpolationModeHighQualityCubic);
                source = (IWICBitmapSource*)scaler;
            }
            wic->CreateFormatConverter(&converter);
            var format = PInvoke.GUID_WICPixelFormat32bppPBGRA;
            converter->Initialize(source, &format, WICBitmapDitherType.WICBitmapDitherTypeNone, null, 0, WICBitmapPaletteType.WICBitmapPaletteTypeCustom);
            IWICBitmap* bitmap;
            wic->CreateBitmapFromSource((IWICBitmapSource*)converter, WICBitmapCreateCacheOption.WICBitmapCacheOnLoad, &bitmap);
            return new Decoded(bitmap);
        }
        finally
        {
            Native.Clear(ref converter);
            Native.Clear(ref scaler);
            Native.Clear(ref frame);
            Native.Release(decoder);
        }
    }
}
