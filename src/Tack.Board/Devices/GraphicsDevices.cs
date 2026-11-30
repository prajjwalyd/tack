using Tack.Board.Interop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct3D;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.Graphics.Imaging;
using Windows.Win32.System.Com;

namespace Tack.Board.Devices;

/// <summary>
/// The native devices the board draws its pictures and text with: Direct3D
/// 11, its DXGI device, Direct2D, Windows Imaging and DirectWrite. Made on a
/// worker thread (Direct3D alone takes ~70 ms on some drivers), then used
/// only on the UI thread. Direct3D is single-threaded with no internal
/// threading, which saved 10 MB while shown in the spike; the board never
/// touches it from two threads at once.
/// </summary>
sealed unsafe class GraphicsDevices : IDisposable
{
    ID3D11Device* _d3d;
    IDXGIDevice* _dxgi;
    ID2D1Device* _d2d;
    IWICImagingFactory* _wic;
    IDWriteFactory* _write;
    ID2D1Factory* _factory;

    GraphicsDevices()
    {
    }

    /// <summary>Direct3D, whose immediate context writes pictures into the compositor's surfaces.</summary>
    public ID3D11Device* Direct3D => _d3d;

    /// <summary>The Direct2D device, for the compositor's graphics device.</summary>
    public void* Direct2D => _d2d;

    public IWICImagingFactory* Imaging => _wic;

    /// <summary>The Direct2D factory, for drawing on the CPU.</summary>
    public ID2D1Factory* Factory => _factory;

    public IDWriteFactory* Write => _write;

    /// <summary>Whether the GPU device was removed or reset since it was made: the board must be made again.</summary>
    public bool Lost
    {
        get
        {
            try
            {
                _d3d->GetDeviceRemovedReason();
                return false;
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                return true;
            }
        }
    }

    /// <summary>
    /// After a burst of drawing: Direct2D lets go of the caches it keeps (glyph
    /// atlases, scratch textures) and the driver of the memory it holds for
    /// the device, as an app going idle should. Drawn surfaces are kept.
    /// </summary>
    public void Trim()
    {
        _d2d->ClearResources(0);
        ID3D11DeviceContext* context;
        _d3d->GetImmediateContext(&context);
        // Trim asks for the state to be cleared first; Direct2D sets its own again on every BeginDraw.
        context->ClearState();
        context->Flush();
        Native.Release(context);
        var three = (IDXGIDevice3*)Native.Query(_d3d, IDXGIDevice3.IID_Guid);
        three->Trim();
        Native.Release(three);
    }

    /// <summary>Makes every device, on the calling thread, which must have COM. Throws if the GPU cannot be used.</summary>
    public static GraphicsDevices Make()
    {
        var devices = new GraphicsDevices();
        try
        {
            devices.MakeAll();
            return devices;
        }
        catch
        {
            devices.Dispose();
            throw;
        }
    }

    void MakeAll()
    {
        var flags = D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT
            | D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_SINGLETHREADED
            | D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_PREVENT_INTERNAL_THREADING_OPTIMIZATIONS;
        ID3D11Device* d3d;
        PInvoke.D3D11CreateDevice(null, D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, HMODULE.Null, flags, null, 0, PInvoke.D3D11_SDK_VERSION, &d3d, null, null)
            .ThrowOnFailure();
        _d3d = d3d;
        _dxgi = (IDXGIDevice*)Native.Query(d3d, IDXGIDevice.IID_Guid);
        ID2D1Device* d2d;
        // Multi-threaded: the compositor's drawing surfaces may lock it from its own side.
        var properties = new D2D1_CREATION_PROPERTIES { threadingMode = D2D1_THREADING_MODE.D2D1_THREADING_MODE_MULTI_THREADED };
        PInvoke.D2D1CreateDevice(_dxgi, &properties, &d2d).ThrowOnFailure();
        _d2d = d2d;
        ID2D1Factory* factory;
        ((ID2D1Resource*)d2d)->GetFactory(&factory);
        _factory = factory;
        var clsid = PInvoke.CLSID_WICImagingFactory2;
        var wicId = IWICImagingFactory.IID_Guid;
        IWICImagingFactory* wic;
        PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &wicId, (void**)&wic).ThrowOnFailure();
        _wic = wic;
        var writeId = IDWriteFactory.IID_Guid;
        IDWriteFactory* write;
        PInvoke.DWriteCreateFactory(DWRITE_FACTORY_TYPE.DWRITE_FACTORY_TYPE_SHARED, &writeId, (void**)&write).ThrowOnFailure();
        _write = write;
    }

    public void Dispose()
    {
        Native.Clear(ref _factory);
        Native.Clear(ref _write);
        Native.Clear(ref _wic);
        Native.Clear(ref _d2d);
        Native.Clear(ref _dxgi);
        Native.Clear(ref _d3d);
    }
}
