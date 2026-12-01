using Tack.Board.Hosting;
using Tack.Core.Appearance;
using Tack.Core.Pinboard.Life;
using Tack.Core.Prints;
using Tack.Core.Settings;
using Tack.Core.Reveal;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board.Harness;

/// <summary>
/// The composition board's development harness: a synthetic board (or a
/// copied Tack home) on the new board, revealed and tucked by hotkey or by
/// the measuring scripts' messages, with pictures of the board alone and its
/// timings in a log. The app's side is <see cref="FakeActions"/>: what the
/// pointer and drops ask for is logged, never done. Never shipped.
/// </summary>
static class Program
{
    /// <summary>After a reveal, until the swing has settled and a picture is taken, as the XAML board's shot waits.</summary>
    static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(1500);

    /// <summary>Why the board comes down: the hotkey, so it takes the keyboard, unless <c>--tray</c>.</summary>
    static RevealReason s_reason = RevealReason.Hotkey;

    [STAThread]
    static int Main(string[] args)
    {
        var options = HarnessOptions.Parse(args);
        HarnessLog.To(options.Log);
        if (options.Uia is [var pid, _, ..] uia)
        {
            return Uia.UiaCommands.Run(uint.Parse(pid, System.Globalization.CultureInfo.InvariantCulture), uia[1..]);
        }
        if (options.MakeHome is { } home)
        {
            SyntheticHome.WriteAsync(home, options.Prints, options.Felt, options.Frame, options.Paper).GetAwaiter().GetResult();
            HarnessLog.Write($"home: {options.Prints} prints in {home}");
            return 0;
        }
        s_reason = options.Tray ? RevealReason.Tray : RevealReason.Hotkey;
        var (prints, settings) = Load(options);
        HarnessLog.Write($"ready: {prints.Count} prints, idle");
        var ui = new SystemUiQueue();
        var feed = new BoardFeed(ui);
        var look = Look(settings, options);
        var actions = new FakeActions(feed, look) { TakesKeyboard = options.Keyboard };
        actions.Use(prints);
        using var board = new CompositionBoard(ui, actions, feed, new BoardOptions(options.Theme, options.Reduced ? true : null, options.Grace));
        actions.KeyboardWindow = () => board.KeyboardWindow;
        var scenes = new HarnessScenes(board, actions, look, ui);
        board.Measured += line => HarnessLog.Write(line);
        board.PointerLeft += () =>
        {
            HarnessLog.Write("pointer left");
            // As the app's edge poller says it once the window goes click-through.
            feed.RaisePointerLeft();
        };
        board.Said += text => HarnessLog.Write($"said: {text}");
        board.Announced += text => HarnessLog.Write($"announced: {text}");
        IUiTimer? shot = options.Shot is { } file ? ui.CreateTimer(Settle, () => Picture(board, file, quit: true)) : null;
        if (options.Reveal)
        {
            ui.Post(() =>
            {
                scenes.Reveal(s_reason);
                shot?.Start();
            });
        }
        using var curtain = new Curtain();
        HarnessWindow.Run(command => Handle(board, scenes, command, () => Stills(board, curtain, ui, scenes, command)));
        return 0;
    }

    static (IReadOnlyList<Print>, TackSettings) Load(HarnessOptions options)
    {
        if (options.Home is { } home)
        {
            return HomeBoard.LoadAsync(home).GetAwaiter().GetResult();
        }
        return (SyntheticBoard.MakeAsync(options.Prints).GetAwaiter().GetResult(), new TackSettings());
    }

    /// <summary>The board's look: the home's settings, with the command line's felt, frame and paper over them.</summary>
    static BoardLook Look(TackSettings settings, HarnessOptions options)
    {
        var look = BoardLook.Of(settings);
        return look with
        {
            Felt = options.Felt is { } felt ? Felt.Parse(felt) : look.Felt,
            Frame = options.Frame is { } frame ? Frame.Parse(frame) : look.Frame,
            Paper = options.Paper is { } paper ? NotePaper.Parse(paper) : look.Paper,
            Sound = look.Sound && !options.Mute,
            Flight = look.Flight && !options.NoFlight,
            Speed = options.Speed ?? look.Speed,
        };
    }

    static void Handle(CompositionBoard board, HarnessScenes scenes, HarnessWindow.Command command, Action stills)
    {
        HarnessLog.Write($"command: {command}");
        switch (command)
        {
            case HarnessWindow.Command.Reveal:
                scenes.Reveal(s_reason);
                break;
            case HarnessWindow.Command.Tuck:
                scenes.Tuck();
                break;
            case HarnessWindow.Command.Toggle when board.State is LifeState.FrameFirst or LifeState.Shown:
                scenes.Tuck();
                break;
            case HarnessWindow.Command.Toggle:
                scenes.Reveal(s_reason);
                break;
            case HarnessWindow.Command.Snip or HarnessWindow.Command.SnipWithTip:
                _ = scenes.SnipAsync(tip: command == HarnessWindow.Command.SnipWithTip);
                break;
            case HarnessWindow.Command.Fall or HarnessWindow.Command.Quiet:
                scenes.Remove(command == HarnessWindow.Command.Fall ? Removal.Fall : Removal.Quiet);
                break;
            case HarnessWindow.Command.Notice:
                scenes.Notice();
                break;
            case HarnessWindow.Command.Keep:
                scenes.Keep();
                break;
            case HarnessWindow.Command.Copy:
                scenes.Copy();
                break;
            case HarnessWindow.Command.Empty:
                scenes.Empty();
                break;
            case HarnessWindow.Command.Clear:
                scenes.Clear();
                break;
            case HarnessWindow.Command.Undo:
                scenes.Undo();
                break;
            case >= HarnessWindow.Command.StillSnip:
                stills();
                break;
            case HarnessWindow.Command.EndGrace:
                board.EndGrace();
                HarnessLog.Write($"state: {board.State}");
                break;
            case HarnessWindow.Command.LoseDevice:
                board.LoseDevice();
                break;
            case HarnessWindow.Command.Picture:
                Picture(board, Path.Combine(Path.GetTempPath(), $"tack-board-harness-{DateTime.Now:yyyyMMdd-HHmmss}.png"), quit: false);
                break;
            case HarnessWindow.Command.Quit:
                HarnessWindow.Quit();
                break;
        }
    }

    /// <summary>Stills of the board beyond its rectangle: a snip flying in (and its tip), the notice, or the board as it is.</summary>
    static void Stills(CompositionBoard board, Curtain curtain, IUiQueue ui, HarnessScenes scenes, HarnessWindow.Command command)
    {
        switch (command)
        {
            case HarnessWindow.Command.StillSnip:
                Harness.Stills.Take(board, curtain, ui, "flight", 200, 350, 500, 650, 800, 1000, 1600);
                _ = scenes.SnipAsync(tip: false);
                break;
            case HarnessWindow.Command.StillTip:
                Harness.Stills.Take(board, curtain, ui, "tip", 2400, 3200);
                _ = scenes.SnipAsync(tip: true);
                break;
            case HarnessWindow.Command.StillNotice:
                Harness.Stills.Take(board, curtain, ui, "notice", 700);
                scenes.Notice();
                break;
            case HarnessWindow.Command.StillClear:
                Harness.Stills.Take(board, curtain, ui, "clear", 120, 300, 600, 1200, 3500, 5600);
                scenes.Clear();
                break;
            default:
                Harness.Stills.Take(board, curtain, ui, "board", 150);
                break;
        }
    }
    static void Picture(CompositionBoard board, string file, bool quit)
    {
        HarnessLog.Write(BoardPicture.Save(board, file) ? $"picture: {file}" : "picture: the board is not down");
        if (quit)
        {
            HarnessWindow.Quit();
        }
    }
}
