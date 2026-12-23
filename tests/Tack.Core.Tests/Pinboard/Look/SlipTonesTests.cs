using Tack.Core.Appearance;
using Tack.Core.Pinboard.Look;

namespace Tack.Core.Tests.Pinboard.Look;

/// <summary>The paper slips' colours: golden values from Tack 0.2's own hint colours run as it shipped, and that the ink reads on every paper.</summary>
public class SlipTonesTests
{
    /// <summary>Each paper's slip and its ink's alpha, light then dark, as 0.2 made them.</summary>
    public static TheoryData<string, string, double, string, double> Golden => new()
    {
        { "white", "#fbfaf7", 0.82, "#e9e6df", 0.82 },
        { "cream", "#f6ecd4", 0.82, "#e4d9c0", 0.83 },
        { "butter", "#fbeca6", 0.82, "#e9d996", 0.83 },
        { "blush", "#f6d7da", 0.82, "#e4c6c6", 0.87 },
        { "sky", "#d3e4f7", 0.82, "#c4d2df", 0.85 },
        { "mint", "#d2ecdb", 0.82, "#c3d9c6", 0.85 },
    };

    [Theory]
    [MemberData(nameof(Golden))]
    public void Every_paper_gives_the_slip_it_had(string id, string light, double ink, string dark, double darkInk)
    {
        var paper = NotePaper.Parse(id);
        var (l, d) = (SlipTones.For(paper, false), SlipTones.For(paper, true));
        Assert.Equal((light, new Rgba(44, 34, 24, ink)), (l.Paper.ToHex(), l.Ink));
        Assert.Equal((dark, new Rgba(44, 34, 24, darkInk)), (d.Paper.ToHex(), d.Ink));
    }

    [Fact]
    public void The_slips_ink_reads_at_7_to_1_on_every_paper()
    {
        foreach (var dark in new[] { false, true })
        {
            foreach (var preset in NotePaper.Presets)
            {
                var tones = SlipTones.For(new NotePaper(preset), dark);
                Assert.True(Contrast.Ratio(tones.Ink.Rgb.Over(tones.Ink.A, tones.Paper), tones.Paper) >= 7, $"{preset.Id} dark={dark}");
            }
        }
    }

    [Fact]
    public void A_slip_is_cut_from_the_note_paper_lighter_than_it_nowhere()
    {
        foreach (var preset in NotePaper.Presets)
        {
            foreach (var dark in new[] { false, true })
            {
                var (note, slip) = (PaperTones.For(new NotePaper(preset), dark).Paper, SlipTones.For(new NotePaper(preset), dark).Paper);
                Assert.True(slip.R <= note.R && slip.G <= note.G && slip.B <= note.B, $"{preset.Id} dark={dark}");
            }
        }
    }
}
