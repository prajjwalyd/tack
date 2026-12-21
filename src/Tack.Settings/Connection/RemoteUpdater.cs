using Tack.Core.Updates;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Settings.Connection;

/// <summary>
/// Updates as Settings sees them: Tack's updater, reached over the pipe. The
/// status is what Tack last sent; a check or an install runs in Tack and
/// answers with the status it ends in. UI thread.
/// </summary>
sealed class RemoteUpdater : IUpdater
{
    readonly TackLink _link;

    public RemoteUpdater(TackLink link)
    {
        (_link, Status) = (link, link.First.Update);
        link.Received += message =>
        {
            if (message is UpdateChanged changed)
            {
                Status = changed.Status;
                StatusChanged?.Invoke();
            }
        };
    }

    public UpdateStatus Status { get; private set; }

    public event Action? StatusChanged;

    public async Task<UpdateStatus?> CheckAsync() =>
        (await _link.AskAsync<UpdateAnswer>(ask => new CheckForUpdate(ask)))?.Status;

    public async Task<UpdateStatus?> InstallAsync() =>
        (await _link.AskAsync<UpdateAnswer>(ask => new InstallUpdate(ask)))?.Status;
}
