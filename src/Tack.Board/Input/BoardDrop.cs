using Tack.Core.Captures;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Input;
using Tack.Core.Threading;
using Tack.Services;
using Tack.Services.Pinboard;

namespace Tack.Board.Input;

/// <summary>
/// Dropping onto the board to pin: PNG and JPEG files as pictures (a virtual
/// file's too, an attachment dragged out of a mail app), any other file or
/// folder where it is, a link or text (<see cref="DropRules"/>), with the "Drop
/// to pin" cue and the copy cursor while something pinnable is carried over it.
/// Only while the board is down, and never a print being dragged out of it. The
/// drag's own picture keeps following the pointer over the board (the shell's
/// drop target helper). A drop that cannot be pinned says why. UI thread only.
/// </summary>
sealed class BoardDrop(BoardSight sight, IBoardActions actions, IUiQueue ui)
{
    const uint None = 0;
    const uint Copy = 1;

    readonly DropHelper _helper = new();

    /// <summary>What the drag over the board could do, whether or not the board takes it now.</summary>
    uint _effect;

    /// <summary>A short message for under the board ("Can't pin that image"), for the notice.</summary>
    public event Action<string>? Said;

    /// <summary>The cue covers the board (true), or no longer does, after a drop (the second true) or not.</summary>
    public event Action<bool, bool>? Covered;

    /// <summary>A drag that came over the board left it, or was given up over it: its loop held the pointer, so the board heard no leave.</summary>
    public event Action? Left;

    bool Takes => sight.Revealed && sight.DraggingId is null && sight.Frame is not null;

    uint Effect(uint offered) => Takes ? _effect & offered : None;

    public uint Enter(nint data, long point, uint offered)
    {
        _effect = DropData.Pinnable(data) ? Copy : None;
        var effect = Effect(offered);
        _helper.Enter(sight.Frame?.Input.Handle ?? 0, data, point, effect);
        Cue(effect != None);
        return effect;
    }

    public uint Over(long point, uint offered)
    {
        var effect = Effect(offered);
        _helper.Over(point, effect);
        // A drag enters once: over a board going up that comes down again under it, the cue comes with the board.
        if (sight.Frame is { } frame && frame.Cue.Shown != (effect != None))
        {
            Cue(effect != None);
        }
        return effect;
    }

    /// <summary>The drag left the board, or was given up over it.</summary>
    public void Leave()
    {
        _helper.Leave();
        Cue(false);
        Left?.Invoke();
    }

    public uint Dropped(nint data, long point, uint offered)
    {
        var effect = Effect(offered);
        _helper.Drop(data, point, effect);
        Cue(false, dropped: true);
        if (effect == None)
        {
            return None;
        }
        try
        {
            // Read while the drop holds its data: the pictures' own files outlast it, and a virtual file's contents are read now.
            var (plan, contents) = DropData.Read(data);
            Pin(plan, contents);
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: could not read a drop: {e.Message}");
            Say(Notices.Failed);
        }
        return Copy;
    }

    /// <summary>The board is going: no cue stays up.</summary>
    public void Tucking() => Cue(false);

    void Cue(bool on, bool dropped = false)
    {
        if (sight.Frame is { } frame && sight.Theme() is { } theme)
        {
            frame.Cue.Show(on, frame.Width, theme, sight.Painting());
            Covered?.Invoke(on, dropped);
        }
    }

    void Pin(DropPlan plan, IReadOnlyDictionary<DroppedFile, byte[]> contents)
    {
        switch (plan.Outcome)
        {
            case DropOutcome.Text:
                actions.PinText(plan.Text!);
                break;
            case DropOutcome.NotPinnable:
                Say(Notices.NoPlace);
                break;
            case DropOutcome.BadImage:
                Say(Notices.BadImage);
                break;
            case DropOutcome.Files:
                if (plan.Links.Count > 0)
                {
                    actions.PinFiles([.. plan.Links.Select(file => file.Path!)]);
                }
                foreach (var image in plan.Images)
                {
                    if (contents.TryGetValue(image, out var bytes))
                    {
                        actions.PinImage(string.IsNullOrEmpty(image.Name) ? "Image.png" : image.Name, bytes);
                        continue;
                    }
                    _ = PinImage(image);
                }
                break;
        }
        if (plan.Over > 0)
        {
            Say(Notices.TooMany);
        }
    }

    /// <summary>Reads a dropped picture off the UI thread, then pins it there; one that cannot be read says so.</summary>
    async Task PinImage(DroppedFile image)
    {
        var bytes = await Task.Run(() => Bytes(image.Path));
        ui.Post(() =>
        {
            if (bytes is null)
            {
                Say(Notices.BadImage);
                return;
            }
            actions.PinImage(string.IsNullOrEmpty(image.Name) ? "Image.png" : image.Name, bytes);
        });
    }

    /// <summary>A dropped picture's bytes, at most 40 MB; null if it cannot be read.</summary>
    static byte[]? Bytes(string? path)
    {
        try
        {
            return path is null || DroppedImage.TooLarge(new FileInfo(path).Length) ? null : File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    void Say(string text)
    {
        DevTrace.Write($"board: {text}");
        Said?.Invoke(text);
    }
}
