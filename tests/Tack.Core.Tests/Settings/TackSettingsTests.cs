using Tack.Core.Appearance;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Core.Storage;
using static Tack.Core.Tests.Storage.StorageFixture;

namespace Tack.Core.Tests.Settings;

/// <summary>The settings as board.json holds them, read and written the way the app does.</summary>
public class TackSettingsTests
{
    static TackSettings Read(string fields) => Parse($$"""{ "prints": [], {{fields}} }""").Saved.Settings;

    static string Written(TackSettings settings)
    {
        using var scratch = new Scratch("settings");
        var file = Path.Combine(scratch.Path, "board.json");
        BoardFile.Write(file, Snapshot.Of([], [], settings));
        return File.ReadAllText(file);
    }

    [Fact]
    public void The_new_settings_default_to_the_way_it_always_was()
    {
        var settings = new TackSettings();
        Assert.Equal(RevealSpeed.Normal, settings.Reveal);
        Assert.True(settings.Flight, "captures fly in");
        Assert.False(settings.Slide, "the board swings down");
        Assert.Equal(100, settings.BoardSize);
        Assert.Equal(Felt.Default, settings.Appearance.Felt);
        Assert.Equal("aluminium", settings.Appearance.Frame.Id);
        Assert.Equal("white", settings.Appearance.Paper.Id);
        Assert.True(settings.Updates.Check);
    }

    [Fact]
    public void Pinning_copies_is_opt_in_and_survives_a_restart()
    {
        Assert.False(new TackSettings().PinCopies);
        Assert.False(Read("\"sound\": true").PinCopies);
        foreach (var on in new[] { true, false })
        {
            var json = Written(new TackSettings { PinCopies = on });
            Assert.Equal(on, Parse(json).Saved.Settings.PinCopies);
        }
    }

    [Fact]
    public void They_are_saved_as_camel_case_json()
    {
        var json = Written(new TackSettings());
        Assert.Contains("\"reveal\": \"normal\",\n  \"flight\": true,\n  \"slide\": false,\n  \"boardSize\": 100,", json);
        Assert.Contains("\"appearance\": {\n    \"felt\": \"green\",\n    \"frame\": \"aluminium\",\n    \"paper\": \"white\"\n  }", json);
        Assert.Contains("\"updates\": {\n    \"check\": true\n  }", json);
    }

    [Fact]
    public void They_survive_a_round_trip()
    {
        var settings = new TackSettings
        {
            Reveal = RevealSpeed.Instant,
            Flight = false,
            Slide = true,
            BoardSize = 85,
            Appearance = new AppearanceSettings { Felt = Felt.Parse("#A1B2C3"), Frame = Frame.Parse("brass"), Paper = NotePaper.Parse("mint") },
            Updates = new UpdateSettings { Check = false },
        };
        var json = Written(settings);
        Assert.Contains("\"flight\": false,\n  \"slide\": true,\n  \"boardSize\": 85,", json);
        Assert.Contains("\"felt\": \"#a1b2c3\",\n    \"frame\": \"brass\",\n    \"paper\": \"mint\"", json);
        Assert.Equal(settings, Parse(json).Saved.Settings);
    }

    [Fact]
    public void A_file_from_before_them_still_loads_with_the_defaults()
    {
        var settings = Read("""  "sound": false, "edgeReveal": false, "toggleShortcut": "Win+Alt+Q" """);
        Assert.False(settings.Sound || settings.EdgeReveal);
        Assert.Equal("Win+Alt+Q", settings.ToggleShortcut);
        Assert.Equal(RevealSpeed.Normal, settings.Reveal);
        Assert.True(settings.Flight, "a file from before the switch keeps the flight");
        Assert.False(settings.Slide, "a file from before the slide keeps the swing");
        Assert.Equal(100, settings.BoardSize);
        Assert.Equal(new AppearanceSettings(), settings.Appearance);
        Assert.True(settings.Updates.Check);
        // Or with only part of a group.
        Assert.Equal(new TackSettings(), Read("""  "appearance": {}, "updates": {} """));
    }

    [Fact]
    public void Bad_values_fall_back_and_never_stop_the_file_loading()
    {
        var settings = Read("""  "sound": false, "flight": false, "slide": true, "reveal": "turbo", "appearance": { "felt": "#12", "frame": "gold", "paper": 3 }, "updates": { "check": false } """);
        Assert.Equal(RevealSpeed.Normal, settings.Reveal);
        Assert.Equal(new AppearanceSettings(), settings.Appearance);
        Assert.False(settings.Sound || settings.Flight || settings.Updates.Check, "the good values stay");
        Assert.True(settings.Slide);
        var wrongTypes = Read("""  "reveal": 3, "appearance": { "felt": null, "frame": [], "paper": {} } """);
        Assert.Equal((RevealSpeed.Normal, new AppearanceSettings()), (wrongTypes.Reveal, wrongTypes.Appearance));
    }

    [Fact]
    public void The_board_size_snaps_to_a_size_there_is_and_survives_a_bad_value()
    {
        Assert.Equal(115, Read("""  "boardSize": 120 """).BoardSize);
        Assert.Equal(130, Read("""  "boardSize": 1e9 """).BoardSize);
        Assert.Equal(85, Read("""  "boardSize": -4.5 """).BoardSize);
        Assert.Equal(100, Read("""  "boardSize": "big", "sound": false """).BoardSize);
        Assert.False(Read("""  "boardSize": null, "sound": false """).Sound, "the file still loads");
    }

    [Fact]
    public void Each_appearance_setting_falls_back_on_its_own()
    {
        var appearance = Read("""  "appearance": { "felt": "navy", "frame": "gold", "paper": "blush" } """).Appearance;
        Assert.Equal("navy", appearance.Felt.ToString());
        Assert.Equal(Frame.Default, appearance.Frame);
        Assert.Equal("blush", appearance.Paper.Id);
    }

    [Fact]
    public void A_file_from_before_the_frame_and_paper_keeps_its_felt()
    {
        var appearance = Read("""  "appearance": { "felt": "plum" } """).Appearance;
        Assert.Equal("plum", appearance.Felt.ToString());
        Assert.Equal((Frame.Default, NotePaper.Default), (appearance.Frame, appearance.Paper));
    }

    [Fact]
    public void Shortcuts_default_to_win_alt_and_survive_a_bad_value()
    {
        var settings = new TackSettings();
        Assert.Equal("Win+Alt+S", settings.ToggleChord().ToString());
        Assert.Equal("Win+Alt+C", settings.PinChord().ToString());
        var odd = settings with { ToggleShortcut = "Shift+T", PinShortcut = "" };
        Assert.Equal("Win+Alt+S", odd.ToggleChord().ToString());
        Assert.Null(odd.PinChord());
    }

    [Theory]
    [InlineData("Ctrl+C", "Win+Alt+C", "Win+Alt+S", "Win+Alt+C")]
    [InlineData("Win+Alt+S", "control+c", "Win+Alt+S", "Win+Alt+C")]
    [InlineData(" c + CoNtRoL ", "CTRL+C", "Win+Alt+S", "Win+Alt+C")]
    [InlineData("Ctrl+C", "Ctrl+Alt+P", "Win+Alt+S", "Ctrl+Alt+P")]
    [InlineData("Ctrl+Alt+T", "Ctrl+C", "Ctrl+Alt+T", "Win+Alt+C")]
    [InlineData("", "Ctrl+C", "", "Win+Alt+C")]
    [InlineData("Ctrl+C", "", "Win+Alt+S", "")]
    [InlineData("Ctrl+V", "Ctrl+S", "Win+Alt+S", "Win+Alt+C")]
    [InlineData("Ctrl+S", "Ctrl+V", "Win+Alt+S", "Win+Alt+C")]
    public void Saved_reserved_shortcuts_use_defaults_without_changing_the_saved_text(
        string toggle, string pin, string expectedToggle, string expectedPin)
    {
        var settings = Read($$""" "toggleShortcut": "{{toggle}}", "pinShortcut": "{{pin}}" """);
        Assert.Equal(expectedToggle, settings.ToggleChord().ToString());
        Assert.Equal(expectedPin, settings.PinChord().ToString());
        Assert.Equal(toggle, settings.ToggleShortcut);
        Assert.Equal(pin, settings.PinShortcut);
    }

    [Theory]
    [InlineData("Ctrl+Shift+C")]
    [InlineData("Ctrl+Alt+C")]
    [InlineData("Win+Ctrl+C")]
    [InlineData("Win+Alt+C")]
    public void Saved_chords_with_other_modifiers_stay_usable(string chord)
    {
        var settings = new TackSettings { ToggleShortcut = chord, PinShortcut = chord };
        Assert.Equal(chord, settings.ToggleChord().ToString());
        Assert.Equal(chord, settings.PinChord().ToString());
    }
}
