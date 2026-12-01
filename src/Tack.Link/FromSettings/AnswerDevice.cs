namespace Tack.Link.FromSettings;

/// <summary>
/// The person's answer to a device asking to use the board, by its key. Tack
/// says whether it could be given (<see cref="FromTack.DeviceAnswer"/>): not if
/// the device stopped asking meanwhile.
/// </summary>
/// <param name="Ask">This question's number, which the answer carries back.</param>
public sealed record AnswerDevice(int Ask, string Key, bool Allow) : LinkMessage;
