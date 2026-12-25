using Tack.Board.Hosting;
using Tack.Core.Appearance;
using Tack.Core.Pinboard.Life;
using Tack.Core.Prints;
using Tack.Core.Settings;
using Tack.Core.Reveal;
using Tack.Core.Threading;
using Tack.Core.Updates;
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
    /// <summary>After a reveal, until the swing has settled and a picture is taken.</summary>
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
            SyntheticHome.WriteAsync(home, options.Prints, options.Felt, options.Frame, options.Paper, options.Size).GetAwaiter().GetResult();
            HarnessLog.Write($"home: {options.Prints} prints in {home}");
            return 0;
        }
        s_reason = options.Edge ? RevealReason.Edge : options.Tray ? RevealReason.Tray : RevealReason.Hotkey;
        var (prints, settings) = Load(options);
        HarnessLog.Write($"ready: {prints.Count} prints, idle");
        var ui = new SystemUiQueue();
        var feed = new BoardFeed(ui);
        var look = Look(settings, options);
        var actions = new FakeActions(feed, look) { TakesKeyboard = options.Keyboard };
        actions.Use(prints);
        using var board = new CompositionBoard(ui, actions, feed, new BoardOptions(options.Theme, options.Reduced ? true : null, options.Grace));
        if (options.Update is { } version)
        {
            board.ShowUpdate(UpdateWords.BoardLabel(UpdateStatus.Found(version, null, 0)), () => HarnessLog.Write("open updates"));
        }
        actions.KeyboardWindow = () => board.KeyboardWindow;
        var scenes = new HarnessScenes(board, actions, look, ui, BoardSizes.Scale(options.Size ?? settings.BoardSize));
        board.Measured += line => HarnessLog.Write(line);
        board.PointerLeft += () => HarnessLog.Write("pointer left");
        board.PointerArrived += () => HarnessLog.Write("pointer arrived");
        board.PressedBeside += () => HarnessLog.Write("pressed beside");
        board.Said += text => HarnessLog.Write($"said: {text}");
        board.Announced += text => HarnessLog.Write($"announced: {text}");
        using var curtain = new Curtain();
        void Picture(string file, bool quit) => BoardPicture.Save(board, curtain, ui, file, saved =>
        {
            HarnessLog.Write(saved ? $"picture: {file}" : "picture: the board is not down");
            if (quit)
            {
                HarnessWindow.Quit();
            }
        });
        IUiTimer? shot = options.Shot is { } file ? ui.CreateTimer(Settle, () => Picture(file, quit: true)) : null;
        if (options.Reveal)
        {
            ui.Post(() =>
            {
                scenes.Reveal(s_reason);
                shot?.Start();
            });
        }
        var drags = new DragScenes(board, actions, scenes, curtain, ui);
        var previews = new PreviewScenes(board, actions, scenes, curtain, ui, look);
        HarnessWindow.Run(command => Handle(board, scenes, command, () => Stills(board, curtain, ui, scenes, drags, previews, command), Picture));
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

    /// <summary>The board's look: the home's settings, with the command line's felt, frame, paper, sound, flight, slide and speed over them.</summary>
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
            Slide = look.Slide || options.Slide,
            Speed = options.Speed ?? look.Speed,
        };
    }

    static void Handle(CompositionBoard board, HarnessScenes scenes, HarnessWindow.Command command, Action stills, Action<string, bool> picture)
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
                picture(Path.Combine(Path.GetTempPath(), $"tack-board-harness-{DateTime.Now:yyyyMMdd-HHmmss}.png"), false);
                break;
            case HarnessWindow.Command.Quit:
                HarnessWindow.Quit();
                break;
        }
    }

    /// <summary>Stills of the board beyond its rectangle, of each motion: a snip flying in (and its tip), the notice, a clear, a fall, a quiet unpin, a keep, a reorder, a reveal, a print dragged along the row (<see cref="DragScenes"/>); quick reveals and tucks with the board's reach probed; films of a snip flying in (onto the board down, two at once, or with the board coming down for it), of the previews a change in Settings plays (<see cref="PreviewScenes"/>) and of a clear; or the board as it is.</summary>
    static void Stills(CompositionBoard board, Curtain curtain, IUiQueue ui, HarnessScenes scenes, DragScenes drags, PreviewScenes previews, HarnessWindow.Command command)
    {
        switch (command)
        {
            case >= HarnessWindow.Command.FilmPreviewSlide and <= HarnessWindow.Command.FilmPreviewReplay:
                previews.Film(command);
                break;
            case HarnessWindow.Command.StillDrag:
                drags.Along();
                break;
            case HarnessWindow.Command.StillDragEdge:
                drags.Edge();
                break;
            case HarnessWindow.Command.StillDragCancel:
                drags.Escape();
                break;
            case HarnessWindow.Command.StillDragOut:
                drags.Out();
                break;
            case HarnessWindow.Command.StillDragTuck:
                drags.Tuck();
                break;
            case HarnessWindow.Command.StillSnip:
                Harness.Stills.Take(board, curtain, ui, "flight", 200, 350, 500, 650, 800, 1000, 1600);
                _ = scenes.SnipAsync(tip: false);
                break;
            case HarnessWindow.Command.StillTip:
                Harness.Stills.Take(board, curtain, ui, "tip", [.. Enumerable.Range(0, 25).Select(i => 1300 + 50 * i)]);
                _ = scenes.SnipAsync(tip: true);
                break;
            case HarnessWindow.Command.StillNotice:
                Motion(board, curtain, ui, "notice", scenes.Notice, 0, 40, 80, 120, 160, 220, 400);
                break;
            case HarnessWindow.Command.StillClear:
                Motion(board, curtain, ui, "clear", scenes.Clear, 60, 120, 180, 240, 300, 400, 500, 600, 800, 1200, 3500, 5600);
                break;
            case HarnessWindow.Command.StillQuiet:
                Motion(board, curtain, ui, "quiet", () => scenes.Remove(Removal.Quiet), 40, 120, 200, 280, 360, 500, 800);
                break;
            case HarnessWindow.Command.StillFall:
                Motion(board, curtain, ui, "fall", () => scenes.Remove(Removal.Fall), 30, 100, 200, 300, 400, 520, 900, 1400);
                break;
            case HarnessWindow.Command.StillKeep:
                Motion(board, curtain, ui, "keep", scenes.Keep, [60, 160, 300, .. Enumerable.Range(0, 18).Select(i => 400 + 25 * i), 1100]);
                break;
            case HarnessWindow.Command.StillReorder:
                Motion(board, curtain, ui, "reorder", scenes.Reorder, 450, 550, 650, 750, 850, 950, 1100, 1400);
                break;
            case HarnessWindow.Command.StillReveal:
                Motion(board, curtain, ui, "reveal", () => scenes.Reveal(s_reason), 0, 40, 80, 120, 200, 300, 450, 700, 1100);
                scenes.Tuck();
                break;
            case HarnessWindow.Command.StillStress:
                RevealStress.Run(board, curtain, ui, scenes, s_reason);
                break;
            case HarnessWindow.Command.FilmSnip or HarnessWindow.Command.FilmTuckedSnip:
                Film.Take(board, curtain, ui, command == HarnessWindow.Command.FilmSnip ? "snip" : "tucked-snip", 1700, () => _ = scenes.SnipAsync(tip: false));
                break;
            case HarnessWindow.Command.FilmTwoSnips:
                Film.Take(board, curtain, ui, "two-snips", 2000, () =>
                {
                    _ = scenes.SnipAsync(tip: false);
                    Harness.Stills.After(ui, 250, "second snip", () => _ = scenes.SnipAsync(tip: false));
                });
                break;
            case HarnessWindow.Command.FilmClear:
                Film.Take(board, curtain, ui, "clear", 4500, scenes.Clear, down: 320);
                break;
            default:
                Harness.Stills.Take(board, curtain, ui, "board", 150);
                break;
        }
    }
    /// <summary>When a motion starts after its stills are asked for: the first still, at 150 ms, shows the board before it.</summary>
    const int Lead = 1000;

    /// <summary>
    /// Stills of a motion, named <paramref name="name"/>: one of the board
    /// before it, then one <paramref name="afterStartMs"/> ms after
    /// <paramref name="start"/> starts it, each.
    /// </summary>
    static void Motion(CompositionBoard board, Curtain curtain, IUiQueue ui, string name, Action start, params int[] afterStartMs)
    {
        Harness.Stills.Take(board, curtain, ui, name, [150, .. afterStartMs.Select(ms => Lead + ms)]);
        Harness.Stills.After(ui, Lead, name, start);
    }
}
