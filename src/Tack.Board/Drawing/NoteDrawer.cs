using System.Numerics;
using Tack.Core.Notes;
using Tack.Core.Pinboard.Look;
using Windows.Win32.Graphics.DirectWrite;

namespace Tack.Board.Drawing;

/// <summary>
/// A paper note's face, as the XAML board's: an index card's rules (a red
/// header rule under the pin, blue rules the text sits on), the text clamped
/// to four lines, or a link's address in blue on three with its domain small
/// at the bottom, and a faint shade where the free corner curls away from the
/// light. High contrast drops the rules and the curl and writes in system colours.
/// </summary>
static unsafe class NoteDrawer
{
    /// <summary>About four lines: the paper clamps the rest.</summary>
    const int MaxChars = 360;
    const float RedRule = 16;
    static readonly float[] BlueRules = [31, 46, 61, 76];
    static readonly Rgba Red = new(222, 72, 72, 0.62);
    static readonly Rgba Blue = new(84, 140, 214, 0.24);
    static readonly Rgb Curl = new(40, 46, 60);

    public static void Draw(Painter painter, NoteBody note, double w, double h, FaceInk ink, IDWriteFactory* write)
    {
        var contrast = ink.Contrast;
        if (!contrast)
        {
            painter.Line(0, RedRule + 0.5f, (float)w, RedRule + 0.5f, 1, Red);
            foreach (var y in BlueRules)
            {
                painter.Line(0, y + 0.5f, (float)w, y + 0.5f, 1, Blue);
            }
        }
        var link = note.Link is not null;
        string text;
        string? domain = null;
        if (note.Link is { } address)
        {
            var bare = Address.Bare(address);
            text = Address.WithBreaks(bare);
            domain = note.Domain ?? bare.Split('/')[0];
        }
        else
        {
            text = Clamp(note.Text.Trim());
        }
        var style = TextStyle.Note;
        using (var words = Words.Lay(write, text, style, (float)(w - 22), link ? 3 : 4, wrap: true, centred: false))
        {
            var colour = link ? (contrast ? ink.LinkText : ink.Note.Link.At(1)) : (contrast ? ink.CanvasText : FaceInk.Ink);
            painter.Text(words.Layout, 11, 18, colour);
        }
        if (domain is not null)
        {
            Domain(painter, domain, w, h, contrast ? ink.LinkText : ink.Note.Domain, write);
        }
        if (!contrast)
        {
            painter.Radial(new RectF(0, 0, w, h), new Vector2((float)w, (float)h), new Vector2((float)(0.7 * w), (float)(0.6 * h)),
                (0, Curl.At(0.06)), (0.7f, Curl.At(0)));
        }
    }

    /// <summary>A link note's foot: the chain link and the domain, small, on one line 8 px up from the bottom.</summary>
    static void Domain(Painter painter, string domain, double w, double h, Rgba colour, IDWriteFactory* write)
    {
        var style = TextStyle.Domain;
        var top = (float)(h - 8 - style.LineHeight);
        LinkIcon.Draw(painter, 11, top + (style.LineHeight - LinkIcon.Size) / 2, colour);
        var left = 11 + LinkIcon.Size + 4;
        using var words = Words.Lay(write, domain, style, (float)(w - 11 - left), 1, wrap: false, centred: false);
        painter.Text(words.Layout, left, top, colour);
    }

    /// <summary>The first <see cref="MaxChars"/> characters, never splitting a pair of surrogates.</summary>
    static string Clamp(string text)
    {
        if (text.Length <= MaxChars)
        {
            return text;
        }
        var end = char.IsHighSurrogate(text[MaxChars - 1]) ? MaxChars - 1 : MaxChars;
        return text[..end];
    }
}
