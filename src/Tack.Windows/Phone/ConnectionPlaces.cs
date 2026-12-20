using System.Net;

namespace Tack.Windows.Phone;

/// <summary>
/// The places for connections to the phone board: so many in all, and fewer for
/// any one address, so one device (or anything else at one address) cannot take
/// them all and keep the others out. Safe on any thread.
/// </summary>
/// <param name="most">Connections open at once, from everywhere.</param>
/// <param name="mostFromOne">Connections open at once from one address.</param>
sealed class ConnectionPlaces(int most, int mostFromOne)
{
    readonly Lock _lock = new();
    readonly Dictionary<IPAddress, int> _from = [];
    int _open;

    /// <summary>Takes a place for a connection from <paramref name="source"/>; false when there is none.</summary>
    public bool Take(IPAddress source)
    {
        lock (_lock)
        {
            var mine = _from.GetValueOrDefault(source);
            if (_open >= most || mine >= mostFromOne)
            {
                return false;
            }
            _open++;
            _from[source] = mine + 1;
            return true;
        }
    }

    /// <summary>Gives back the place a connection from <paramref name="source"/> took.</summary>
    public void Give(IPAddress source)
    {
        lock (_lock)
        {
            _open--;
            if (--_from[source] == 0)
            {
                _from.Remove(source);
            }
        }
    }
}
