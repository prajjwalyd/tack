namespace Tack.Core.Pinboard.Input;

/// <summary>
/// Where a hovered print's card is turned and lifted to, about the pin's
/// centre (50%, <see cref="BoardMetrics.PinY"/>): its buttons ride on it.
/// </summary>
/// <param name="Degrees">The card's turn, clockwise.</param>
/// <param name="LiftY">How far it is moved down (a lift is negative), logical px.</param>
public readonly record struct CardPose(double Degrees, double LiftY);
