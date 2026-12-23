using Tack.Board.Interop;
using Windows.Win32.Graphics.DirectWrite;

namespace Tack.Board.Drawing;

/// <summary>
/// Text laid out with DirectWrite, set as 0.3 set its text: on fixed lines,
/// wrapped or on one line, cut with an ellipsis where it runs out of room, and
/// left-aligned or centred. Released by its owner.
/// </summary>
sealed unsafe class Words : IDisposable
{
    static readonly Guid Layout1 = IDWriteTextLayout1.IID_Guid;
    static readonly Guid Layout4 = IDWriteTextLayout4.IID_Guid;
    static readonly Guid Format3 = IDWriteTextFormat3.IID_Guid;

    /// <summary>A box wide enough for any one line, to measure it.</summary>
    public const float Unbounded = 100_000;

    IDWriteTextLayout* _layout;

    Words(IDWriteTextLayout* layout) => _layout = layout;

    public IDWriteTextLayout* Layout => _layout;

    /// <summary>
    /// <paramref name="text"/> in <paramref name="style"/>, in a box
    /// <paramref name="width"/> wide and at most <paramref name="lines"/> lines tall.
    /// </summary>
    public static Words Lay(IDWriteFactory* write, string text, TextStyle style, float width, int lines, bool wrap, bool centred)
    {
        IDWriteTextFormat* format;
        fixed (char* family = style.Family)
        fixed (char* locale = "en-us")
        {
            write->CreateTextFormat(family, null, (DWRITE_FONT_WEIGHT)style.Weight, DWRITE_FONT_STYLE.DWRITE_FONT_STYLE_NORMAL,
                DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_NORMAL, style.Size, locale, &format);
        }
        IDWriteInlineObject* ellipsis = null;
        try
        {
            format->SetWordWrapping(wrap ? DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_WRAP : DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_NO_WRAP);
            format->SetTextAlignment(centred ? DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_CENTER : DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_LEADING);
            // The weight itself on Segoe UI Variable's weight axis, not the nearest named cut:
            // without it, 500 comes out Semibold, heavier and wider than 0.3's text.
            var three = (IDWriteTextFormat3*)Native.Query(format, Format3);
            var weight = Weight(style);
            three->SetFontAxisValues(&weight, 1);
            Native.Release(three);
            format->SetLineSpacing(DWRITE_LINE_SPACING_METHOD.DWRITE_LINE_SPACING_METHOD_UNIFORM, style.LineHeight, style.LineHeight * style.Baseline);
            write->CreateEllipsisTrimmingSign(format, &ellipsis);
            // Cut at a character: the last line that fits ends in an ellipsis.
            var trimming = new DWRITE_TRIMMING { granularity = DWRITE_TRIMMING_GRANULARITY.DWRITE_TRIMMING_GRANULARITY_CHARACTER };
            format->SetTrimming(&trimming, ellipsis);
            IDWriteTextLayout* layout;
            fixed (char* chars = text)
            {
                write->CreateTextLayout(chars, (uint)text.Length, format, Math.Max(1, width), lines * style.LineHeight, &layout);
            }
            var one = (IDWriteTextLayout1*)Native.Query(layout, Layout1);
            // The letter spacing goes after each character, as 0.3's did.
            one->SetCharacterSpacing(0, style.Spacing, 0, new DWRITE_TEXT_RANGE { startPosition = 0, length = (uint)text.Length });
            Native.Release(one);
            return new Words(layout);
        }
        finally
        {
            Native.Clear(ref ellipsis);
            Native.Release(format);
        }
    }

    /// <summary>Sets <paramref name="length"/> characters from <paramref name="start"/> heavier: what the words stress.</summary>
    public void Stress(int start, int length)
    {
        // On the weight axis, as the format's own weight is: a named weight would leave it as it was.
        var four = (IDWriteTextLayout4*)Native.Query(_layout, Layout4);
        var weight = Weight(TextStyle.Strong);
        four->SetFontAxisValues(&weight, 1, new DWRITE_TEXT_RANGE { startPosition = (uint)start, length = (uint)length });
        Native.Release(four);
    }

    /// <summary>How many lines it takes, and the widest one's width, px.</summary>
    public (int Lines, float Width) Measure()
    {
        DWRITE_TEXT_METRICS metrics;
        _layout->GetMetrics(&metrics);
        return ((int)Math.Max(1, metrics.lineCount), metrics.widthIncludingTrailingWhitespace);
    }

    /// <summary>How wide <paramref name="text"/> is on one line in <paramref name="style"/>, px.</summary>
    public static double Measure(IDWriteFactory* write, string text, TextStyle style)
    {
        using var words = Lay(write, text, style, Unbounded, 1, wrap: false, centred: false);
        return words.Measure().Width;
    }

    public void Dispose() => Native.Clear(ref _layout);

    static DWRITE_FONT_AXIS_VALUE Weight(TextStyle style) =>
        new() { axisTag = DWRITE_FONT_AXIS_TAG.DWRITE_FONT_AXIS_TAG_WEIGHT, value = style.Weight };
}
