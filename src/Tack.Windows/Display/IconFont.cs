using Windows.Win32;
using Windows.Win32.Graphics.DirectWrite;

namespace Tack.Windows.Display;

/// <summary>
/// Segoe Fluent Icons, the icon font Windows 11 ships. Windows updates it, so a glyph
/// added since its first version may be missing on a PC not yet brought up to date.
/// </summary>
public static unsafe class IconFont
{
    /// <summary>Whether this PC's copy of the font has <paramref name="glyph"/>.</summary>
    public static bool Has(char glyph)
    {
        var id = IDWriteFactory.IID_Guid;
        IDWriteFactory* factory = null;
        IDWriteFontCollection* fonts = null;
        IDWriteFontFamily* family = null;
        IDWriteFont* font = null;
        try
        {
            // The font's calls throw on failure; the factory alone answers with a code.
            if (PInvoke.DWriteCreateFactory(DWRITE_FACTORY_TYPE.DWRITE_FACTORY_TYPE_SHARED, &id, (void**)&factory).Failed)
            {
                return false;
            }
            factory->GetSystemFontCollection(&fonts, false);
            fonts->FindFamilyName("Segoe Fluent Icons", out var index, out var found);
            if (!found)
            {
                return false;
            }
            fonts->GetFontFamily(index, &family);
            family->GetFont(0, &font);
            font->HasCharacter(glyph, out var has);
            return has;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return false;
        }
        finally
        {
            if (font != null) font->Release();
            if (family != null) family->Release();
            if (fonts != null) fonts->Release();
            if (factory != null) factory->Release();
        }
    }
}
