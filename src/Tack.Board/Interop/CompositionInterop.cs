using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

namespace Tack.Board.Interop;

/// <summary>
/// The compositor's three interop interfaces, by hand: a desktop window as a
/// composition target, a Direct2D device as its graphics device, and drawing
/// into a drawing surface with Direct2D. They take and return WinRT objects,
/// which CsWin32 does not project, so their tables are called directly.
/// </summary>
static unsafe class CompositionInterop
{
    static readonly Guid CompositorInterop = new("25297D5C-3AD4-4C9C-B5CF-E36A38512330");
    static readonly Guid CompositorDesktopInterop = new("29E691FA-4567-4DCA-B319-D0F207EB6807");
    static readonly Guid DrawingSurfaceInterop = new("FD04E6E3-FE0C-4C3C-AB19-A07601A576EE");
    static readonly Guid D2DDeviceContext = new("E8F7FE7A-191C-466D-AD95-975678BDA998");

    static void** Table(void* p) => *(void***)p;

    /// <summary>ICompositorDesktopInterop::CreateDesktopWindowTarget: the window's content, above anything else in it.</summary>
    public static DesktopWindowTarget CreateTarget(Compositor compositor, nint hwnd)
    {
        var abi = Native.AbiOf(compositor);
        var interop = Native.Query(abi, CompositorDesktopInterop);
        Native.Release(abi);
        try
        {
            void* target;
            Native.Check(((delegate* unmanaged[Stdcall]<void*, nint, int, void**, int>)Table(interop)[3])(interop, hwnd, 1, &target));
            var result = DesktopWindowTarget.FromAbi((nint)target);
            Native.Release(target);
            return result;
        }
        finally
        {
            Native.Release(interop);
        }
    }

    /// <summary>ICompositorInterop::CreateGraphicsDevice over a Direct2D device: what drawing surfaces are made on.</summary>
    public static CompositionGraphicsDevice CreateGraphicsDevice(Compositor compositor, void* d2dDevice)
    {
        var abi = Native.AbiOf(compositor);
        var interop = Native.Query(abi, CompositorInterop);
        Native.Release(abi);
        try
        {
            void* device;
            Native.Check(((delegate* unmanaged[Stdcall]<void*, void*, void**, int>)Table(interop)[5])(interop, d2dDevice, &device));
            var result = CompositionGraphicsDevice.FromAbi((nint)device);
            Native.Release(device);
            return result;
        }
        finally
        {
            Native.Release(interop);
        }
    }

    /// <summary>
    /// ICompositionDrawingSurfaceInterop::BeginDraw for the whole surface: a
    /// Direct2D device context (the caller releases it) and where the surface's
    /// pixels start in it. <see cref="EndDraw"/> with the interop returned.
    /// </summary>
    public static (nint Context, nint Interop, int X, int Y) BeginDraw(CompositionDrawingSurface surface)
    {
        var abi = Native.AbiOf(surface);
        var interop = Native.Query(abi, DrawingSurfaceInterop);
        Native.Release(abi);
        void* context;
        var iid = D2DDeviceContext;
        long point;
        var hr = ((delegate* unmanaged[Stdcall]<void*, void*, Guid*, void**, long*, int>)Table(interop)[3])(interop, null, &iid, &context, &point);
        if (hr < 0)
        {
            Native.Release(interop);
            Native.Check(hr);
        }
        return ((nint)context, (nint)interop, (int)(point & 0xFFFFFFFF), (int)(point >> 32));
    }

    /// <summary>ICompositionDrawingSurfaceInterop::EndDraw, then releases the interop.</summary>
    public static void EndDraw(nint handle)
    {
        var interop = (void*)handle;
        try
        {
            Native.Check(((delegate* unmanaged[Stdcall]<void*, int>)Table(interop)[4])(interop));
        }
        finally
        {
            Native.Release(interop);
        }
    }
}
