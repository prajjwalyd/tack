using System.Runtime.InteropServices;

namespace Tack.Board.Interop;

/// <summary>
/// Raw COM calls through an interface's table, for the few interop
/// interfaces that take and return WinRT objects, and for releasing what
/// CsWin32's structs hand back. Every pointer handed out is the caller's to release.
/// </summary>
static unsafe class Native
{
    static void** Table(void* p) => *(void***)p;

    /// <summary>QueryInterface; throws if the object has no such interface.</summary>
    public static void* Query(void* p, Guid iid)
    {
        void* result;
        Check(((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)Table(p)[0])(p, &iid, &result));
        return result;
    }

    public static uint Release(void* p) => ((delegate* unmanaged[Stdcall]<void*, uint>)Table(p)[2])(p);

    /// <summary>Releases <paramref name="p"/> if it is set, and clears it.</summary>
    public static void Clear<T>(ref T* p) where T : unmanaged
    {
        if (p != null)
        {
            Release(p);
            p = null;
        }
    }

    /// <summary>A projected WinRT object's own IInspectable, AddRef'd.</summary>
    public static void* AbiOf(object winrt) => (void*)WinRT.MarshalInspectable<object>.FromManaged(winrt);

    /// <summary>Throws for a failed HRESULT, as a <see cref="COMException"/> that keeps it.</summary>
    public static void Check(int hr)
    {
        if (hr < 0)
        {
            Marshal.ThrowExceptionForHR(hr);
        }
    }
}
