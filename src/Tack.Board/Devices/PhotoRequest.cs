namespace Tack.Board.Devices;

/// <summary>A print's thumbnail to decode, at <paramref name="Width"/> by <paramref name="Height"/> pixels.</summary>
/// <param name="Key">Which print, picture and size it is for.</param>
sealed record PhotoRequest(string Key, byte[] Jpeg, int Width, int Height);
