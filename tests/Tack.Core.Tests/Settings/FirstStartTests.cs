using Tack.Core.Settings;
using Tack.Core.Storage;
using static Tack.Core.Tests.Storage.StorageFixture;

namespace Tack.Core.Tests.Settings;

/// <summary>
/// When Tack opens Settings with its welcome: on the very first start on a PC
/// only. An upgrade from 0.2 or 0.3 and Windows' start at sign-in both find
/// the person's board.json and stay in the tray; a second start never gets
/// this far (it asks the running Tack for Settings, with no welcome).
/// </summary>
public class FirstStartTests
{
    [Fact]
    public void Only_a_start_with_no_board_json_at_all_welcomes()
    {
        Assert.True(FirstStart.Welcomes(Loaded.Missing.Instance), "a new PC");
        Assert.False(FirstStart.Welcomes(Loaded.Ok.Instance), "an upgrade, or a start at sign-in");
        Assert.False(FirstStart.Welcomes(new Loaded.Unreadable("not json", "board.json.bak")), "a board that could not be read is not a new PC");
        Assert.False(FirstStart.Welcomes(new Loaded.Unreadable("not json", null)));
    }

    [Fact]
    public void A_pc_with_no_board_json_reads_as_a_first_start()
    {
        using var scratch = new Scratch("first");
        Assert.True(FirstStart.Welcomes(BoardFile.Load(Path.Combine(scratch.Path, "board.json"), 0).Loaded));
    }

    [Fact]
    public void A_board_json_from_tack_0_2_or_0_3_has_no_welcome_waiting()
    {
        var fixture = Fixture("board-v0.2.json");
        var withoutWelcome = string.Join('\n', fixture.Split('\n').Where(line => !line.Contains("\"welcome\"", StringComparison.Ordinal)));
        Assert.NotEqual(fixture, withoutWelcome);
        var (saved, loaded) = Parse(withoutWelcome);
        Assert.Equal(Loaded.Ok.Instance, loaded);
        Assert.False(saved.Settings.Welcome);
        Assert.False(new TackSettings().Welcome);
    }

    [Fact]
    public void A_welcome_still_waiting_is_saved_until_settings_has_shown_it()
    {
        using var scratch = new Scratch("welcome");
        var file = Path.Combine(scratch.Path, "board.json");
        var waiting = new TackSettings { Welcome = true };
        BoardFile.Write(file, Snapshot.Of([], [], waiting));
        Assert.Contains("\"welcome\": true", File.ReadAllText(file));
        Assert.True(BoardFile.Load(file, 0).Saved.Settings.Welcome);
        BoardFile.Write(file, Snapshot.Of([], [], waiting with { Welcome = false }));
        Assert.False(BoardFile.Load(file, 0).Saved.Settings.Welcome);
    }
}
