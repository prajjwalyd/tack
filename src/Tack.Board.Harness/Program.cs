using Tack.Board.Hosting;
using Tack.Core.Appearance;
using Tack.Core.Pinboard.Life;
using Tack.Core.Prints;
using Tack.Core.Settings;
using Tack.Core.Threading;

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
        var actions = new FakeActions(ui);
        using var board = new CompositionBoard(ui, actions, new BoardOptions(options.Theme, options.Reduced ? true : null, options.Grace));
        actions.Board = board;
        board.Measured += line => HarnessLog.Write(line);
        board.PointerLeft += () => HarnessLog.Write("pointer left");
        board.Said += text => HarnessLog.Write($"said: {text}");
        board.SetAppearance(Look(settings, options));
        actions.Use(prints);
        IUiTimer? shot = options.Shot is { } file ? ui.CreateTimer(Settle, () => Picture(board, file, quit: true)) : null;
        if (options.Reveal)
        {
            ui.Post(() =>
            {
                Reveal(board);
                shot?.Start();
            });
        }
        HarnessWindow.Run(command => Handle(board, command));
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
    static BoardAppearance Look(TackSettings settings, HarnessOptions options)
    {
        var look = BoardAppearance.Of(settings);
        return look with
        {
            Felt = options.Felt is { } felt ? Felt.Parse(felt) : look.Felt,
            Frame = options.Frame is { } frame ? Frame.Parse(frame) : look.Frame,
            Paper = options.Paper is { } paper ? NotePaper.Parse(paper) : look.Paper,
        };
    }

    static void Handle(CompositionBoard board, HarnessWindow.Command command)
    {
        HarnessLog.Write($"command: {command}");
        switch (command)
        {
            case HarnessWindow.Command.Reveal:
                Reveal(board);
                break;
            case HarnessWindow.Command.Tuck:
                board.Tuck();
                break;
            case HarnessWindow.Command.Toggle when board.State is LifeState.FrameFirst or LifeState.Shown:
                board.Tuck();
                break;
            case HarnessWindow.Command.Toggle:
                Reveal(board);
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

    static void Reveal(CompositionBoard board) => board.Reveal(BoardPlace.UnderPointer());

    static void Picture(CompositionBoard board, string file, bool quit)
    {
        HarnessLog.Write(BoardPicture.Save(board, file) ? $"picture: {file}" : "picture: the board is not down");
        if (quit)
        {
            HarnessWindow.Quit();
        }
    }
}
