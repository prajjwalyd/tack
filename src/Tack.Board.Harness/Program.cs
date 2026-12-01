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

    [STAThread]
    static int Main(string[] args)
    {
        var options = HarnessOptions.Parse(args);
        HarnessLog.To(options.Log);
        if (options.MakeHome is { } home)
        {
            SyntheticHome.WriteAsync(home, options.Prints, options.Felt, options.Frame, options.Paper).GetAwaiter().GetResult();
            HarnessLog.Write($"home: {options.Prints} prints in {home}");
            return 0;
        }
        var (prints, settings) = Load(options);
        HarnessLog.Write($"ready: {prints.Count} prints, idle");
        var ui = new SystemUiQueue();
        var feed = new BoardFeed(ui);
        var look = Look(settings, options);
        var actions = new FakeActions(feed, look);
        actions.Use(prints);
        using var board = new CompositionBoard(ui, actions, feed, new BoardOptions(options.Theme, options.Reduced ? true : null, options.Grace));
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
                scenes.Reveal(RevealReason.Hotkey);
                shot?.Start();
            });
        }
        using var curtain = new Curtain();
        HarnessWindow.Run(command => Handle(board, scenes, command, () => Film(board, curtain, ui, scenes, command)));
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
        };
    }

    static void Handle(CompositionBoard board, HarnessScenes scenes, HarnessWindow.Command command, Action film)
    {
        HarnessLog.Write($"command: {command}");
        switch (command)
        {
            case HarnessWindow.Command.Reveal:
                scenes.Reveal(RevealReason.Hotkey);
                break;
            case HarnessWindow.Command.Tuck:
                scenes.Tuck();
                break;
            case HarnessWindow.Command.Toggle when board.State is LifeState.FrameFirst or LifeState.Shown:
                scenes.Tuck();
                break;
            case HarnessWindow.Command.Toggle:
                scenes.Reveal(RevealReason.Hotkey);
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
            case >= HarnessWindow.Command.FilmSnip:
                film();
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


    /// <summary>Films the board while a snip flies in (with the tip), a notice shows or a print falls.</summary>
    static void Film(CompositionBoard board, Curtain curtain, IUiQueue ui, HarnessScenes scenes, HarnessWindow.Command command) =>
        Harness.Film.Start(board, curtain, ui, () =>
        {
            switch (command)
            {
                case HarnessWindow.Command.FilmSnip or HarnessWindow.Command.FilmTip:
                    _ = scenes.SnipAsync(tip: command == HarnessWindow.Command.FilmTip);
                    break;
                case HarnessWindow.Command.FilmNotice:
                    scenes.Notice();
                    break;
                default:
                    scenes.Remove(Removal.Fall);
                    break;
            }
        });

    static void Picture(CompositionBoard board, string file, bool quit)
    {
        HarnessLog.Write(BoardPicture.Save(board, file) ? $"picture: {file}" : "picture: the board is not down");
        if (quit)
        {
            HarnessWindow.Quit();
        }
    }
}
