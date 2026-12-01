using Microsoft.UI.Dispatching;
using Tack.Core.Diagnostics;
using Tack.Link;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;
using Tack.Windows.Pipes;

namespace Tack.Settings.Connection;

/// <summary>
/// Settings' end of the pipe to Tack. It connects, says hello and takes the
/// snapshot Tack answers with; from then on it sends what Settings asks and
/// hands what Tack says to the UI thread. An answer goes to the question it
/// answers (<see cref="AskAsync{T}"/>); everything else to
/// <see cref="Received"/>. When the pipe closes, <see cref="Closed"/> is
/// raised once: Tack quit or went away, and Settings closes with it.
/// </summary>
sealed class TackLink
{
    /// <summary>How long Tack has to answer hello: it does so at once unless it is stuck.</summary>
    static readonly TimeSpan s_answerWait = TimeSpan.FromSeconds(5);

    readonly Stream _pipe;
    readonly LinkPeer _peer;
    readonly DispatcherQueue _ui;
    readonly Dictionary<int, TaskCompletionSource<LinkMessage?>> _asked = [];
    int _lastAsk;
    bool _closed;

    TackLink(Stream pipe, Snapshot first, DispatcherQueue ui)
    {
        (_pipe, First, _ui) = (pipe, first, ui);
        _peer = new LinkPeer(pipe);
    }

    /// <summary>What Tack sent first: everything Settings shows.</summary>
    public Snapshot First { get; }

    /// <summary>A message from Tack that answers nothing. UI thread.</summary>
    public event Action<LinkMessage>? Received;

    /// <summary>The pipe closed. UI thread, once.</summary>
    public event Action? Closed;

    /// <summary>
    /// Connects to the Tack whose link is <paramref name="linkName"/>, waiting
    /// up to <paramref name="wait"/> for its pipe. The link, or why there is
    /// none: no Tack answered, or it speaks another protocol (a Mismatch).
    /// </summary>
    public static async Task<(TackLink? Link, Mismatch? Mismatch)> ConnectAsync(string linkName, TimeSpan wait, DispatcherQueue ui)
    {
        if (await LinkPipe.ConnectAsync(linkName, wait).ConfigureAwait(false) is not { } pipe)
        {
            return (null, null);
        }
        try
        {
            using var answer = new CancellationTokenSource(s_answerWait);
            await LinkFrames.WriteAsync(pipe, new Hello(LinkProtocol.Version, Environment.ProcessId), answer.Token).ConfigureAwait(false);
            switch (await LinkFrames.ReadAsync(pipe, answer.Token).ConfigureAwait(false))
            {
                case Snapshot first when first.Protocol == LinkProtocol.Version:
                    return (new TackLink(pipe, first, ui), null);
                case Mismatch mismatch:
                    await pipe.DisposeAsync().ConfigureAwait(false);
                    return (null, mismatch);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or OperationCanceledException)
        {
            DevTrace.Write($"link: Tack did not answer: {e.Message}");
        }
        await pipe.DisposeAsync().ConfigureAwait(false);
        return (null, null);
    }

    /// <summary>Sends <paramref name="message"/> to Tack; nothing if the pipe has closed. Any thread.</summary>
    public void Send(LinkMessage message) => _peer.Send(message);

    /// <summary>
    /// Asks Tack something that it answers: <paramref name="question"/> makes
    /// the message from its number. The answer, or null if the pipe closed
    /// first (Settings is closing then). UI thread.
    /// </summary>
    public async Task<T?> AskAsync<T>(Func<int, LinkMessage> question) where T : LinkMessage
    {
        if (_closed)
        {
            return null;
        }
        var ask = ++_lastAsk;
        var answer = new TaskCompletionSource<LinkMessage?>();
        _asked[ask] = answer;
        _peer.Send(question(ask));
        return await answer.Task as T;
    }

    /// <summary>Starts hearing Tack: call once the listeners are in place, so nothing said is missed.</summary>
    public void Start() => _ = RunAsync();

    async Task RunAsync()
    {
        await _peer.RunAsync(message => _ui.TryEnqueue(() => Take(message)), CancellationToken.None).ConfigureAwait(false);
        await _pipe.DisposeAsync().ConfigureAwait(false);
        _ui.TryEnqueue(Close);
    }

    void Take(LinkMessage message)
    {
        if (message is ILinkReply reply)
        {
            if (_asked.Remove(reply.To, out var answer))
            {
                answer.SetResult(message);
            }
            return;
        }
        Received?.Invoke(message);
    }

    void Close()
    {
        _closed = true;
        foreach (var answer in _asked.Values)
        {
            answer.SetResult(null);
        }
        _asked.Clear();
        Closed?.Invoke();
    }
}
