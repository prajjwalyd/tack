namespace Tack.Board.Devices;

/// <summary>
/// What the device worker decodes once the devices are made, so the UI
/// thread only draws: the art files the board needs now (full paths), and the
/// thumbnails of the prints in view at the pixel size each is drawn.
/// </summary>
sealed record WorkOrder(IReadOnlyList<string> ArtFiles, IReadOnlyList<PhotoRequest> Photos);
