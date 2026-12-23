using Tack.Core.Appearance;
using Tack.Core.Pinboard.Look;

namespace Tack.Core.Tests.Pinboard.Look;

/// <summary>The notice slip's ink: the felt, darkened only as far as it must be to read on the slip.</summary>
public class SlipInkTests
{
    /// <summary>Every felt preset on every note paper, light and dark, as the board has them.</summary>
    public static TheoryData<string, string, bool> Boards()
    {
        var boards = new TheoryData<string, string, bool>();
        foreach (var felt in Felt.Presets)
        {
            foreach (var paper in NotePaper.Presets)
            {
                boards.Add(felt.Id, paper.Id, false);
                boards.Add(felt.Id, paper.Id, true);
            }
        }
        return boards;
    }

    [Theory]
    [MemberData(nameof(Boards))]
    public void Every_felt_reads_on_every_slip_in_both_themes(string felt, string paper, bool dark)
    {
        var tones = FeltTones.For(Felt.Parse(felt), default, dark);
        var slip = SlipTones.For(NotePaper.Parse(paper), dark).Paper;
        var ink = SlipInk.On(tones.Felt, slip);
        Assert.True(Contrast.Ratio(ink, slip) >= SlipInk.MinContrast, $"{felt} on {paper}: {ink}");
        AssertDarkerOrSame(tones.Felt, ink);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_pale_custom_felt_is_darkened_until_it_reads_on_sky_paper(bool dark)
    {
        var slip = SlipTones.For(NotePaper.Parse("sky"), dark).Paper;
        var pale = new Rgb(0xcf, 0xe8, 0xff);
        var raw = SlipInk.On(pale, slip);
        Assert.NotEqual(pale, raw);
        Assert.True(Contrast.Ratio(raw, slip) >= SlipInk.MinContrast);
        AssertDarkerOrSame(pale, raw);
        // As the board fits it: the felt it draws, then the ink from that.
        var felt = FeltTones.For(Felt.Parse("#cfe8ff"), default, dark).Felt;
        Assert.True(Contrast.Ratio(SlipInk.On(felt, slip), slip) >= SlipInk.MinContrast);
    }

    [Fact]
    public void A_felt_that_reads_already_is_used_as_it_is()
    {
        var green = Rgb.Parse("#24503f");
        Assert.Equal(green, SlipInk.On(green, Rgb.Parse("#fbfaf7")));
    }

    [Fact]
    public void It_is_only_as_dark_as_it_must_be()
    {
        var (pale, slip) = (new Rgb(0xcf, 0xe8, 0xff), Rgb.Parse("#d3e4f7"));
        var ink = SlipInk.On(pale, slip);
        var share = Enumerable.Range(0, 50).Select(i => 1 - 0.02 * i).First(s => pale.Mix(s, new Rgb(0, 0, 0)).Rounded() == ink);
        Assert.True(Contrast.Ratio(pale.Mix(share + 0.02, new Rgb(0, 0, 0)).Rounded(), slip) < SlipInk.MinContrast);
    }

    [Fact]
    public void Black_when_nothing_reads()
    {
        var slip = new Rgb(30, 30, 30);
        Assert.Equal(new Rgb(0, 0, 0), SlipInk.On(Rgb.Parse("#24503f"), slip));
    }

    /// <summary>Every channel the same or darker, in the same proportions: the felt's own hue.</summary>
    static void AssertDarkerOrSame(Rgb felt, Rgb ink)
    {
        Assert.True(ink.R <= felt.R && ink.G <= felt.G && ink.B <= felt.B, $"{ink} lighter than {felt}");
        var brightest = Math.Max(felt.R, Math.Max(felt.G, felt.B));
        var share = Math.Max(ink.R, Math.Max(ink.G, ink.B)) / brightest;
        foreach (var (f, i) in new[] { (felt.R, ink.R), (felt.G, ink.G), (felt.B, ink.B) })
        {
            Assert.InRange(i, f * share - 1, f * share + 1);
        }
    }
}
