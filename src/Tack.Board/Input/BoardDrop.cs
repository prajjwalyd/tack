using Tack.Core.Captures;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Input;
using Tack.Core.Threading;
using Tack.Services;
using Tack.Services.Pinboard;

namespace Tack.Board.Input;

/// <summary>
/// Dropping onto the board to pin, as the XAML board's drop target: PNG and
/// JPEG files as pictures, any other file or folder where it is, a link or
/// text (<see cref="DropRules"/>), with the "Drop to pin" cue and the copy
/// cursor while something pinnable is carried over it. Only while the board
/// is down, and never a print being dragged out of it. The drag's own
/// picture keeps following the pointer over the board (the shell's drop
/// target helper). A drop that cannot be pinned says why. UI thread only.
/// </summary>
sealed class BoardDrop(BoardSight sight, IBoardActions actions, IUiQueue ui)
{
    const uint None = 0;
    const uint Copy = 1;

    readonly DropHelper _helper = new();
    uint _effect;

    /// <summary>A short message for under the board ("Can't pin that image"): the notice is a later part's, so it is only told.</summary>
    public event Action<string>? Said;

    bool Takes => sight.Revealed && sight.DraggingId is null && sight.Frame is not null;

    public uint Enter(nint data, long point, uint offered)
    {
        _effect = Takes && DropData.Pinnable(data) && (offered & Copy) != 0 ? Copy : None;
        _helper.Enter(sight.Frame?.Input.Handle ?? 0, data, point, _effect);
        Cue(_effect != None);
        return _effect;
    }

    public uint Over(long point, uint offered)
    {
        var effect = Takes && (offered & Copy) != 0 ? _effect : None;
        _helper.Over(point, effect);
        return effect;
    }

    /// <summary>The drag left the board, or was given up over it.</summary>
    public void Leave()
    {
        _helper.Leave();
        Cue(false);
    }

    public uint Dropped(nint data, long point, uint offered)
    {
        _helper.Drop(data, point, _effect);
        Cue(false);
        if (!Takes || _effect == None)
        {
            return None;
        }
        try
        {
            // Read while the drop holds its data; the pictures' own files outlast it.
            Pin(DropData.Read(data));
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

    void Cue(bool on)
    {
        if (sight.Frame is { } frame && sight.Theme() is { } theme)
        {
            frame.Cue.Show(on, frame.Width, theme, sight.Painting());
        }
    }

    void Pin(DropPlan plan)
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
