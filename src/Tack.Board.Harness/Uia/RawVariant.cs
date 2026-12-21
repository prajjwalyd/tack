using System.Runtime.InteropServices;

namespace Tack.Board.Harness.Uia;

/// <summary>A VARIANT's 24 bytes, as the COM generator can pass them: its type, then its value (a number, a bool or a BSTR pointer).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RawVariant
{
    public ushort Type;
    public ushort Reserved1;
    public ushort Reserved2;
    public ushort Reserved3;
    public long Value;
    public long Extra;
}
