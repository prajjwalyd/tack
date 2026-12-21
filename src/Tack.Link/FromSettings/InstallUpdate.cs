namespace Tack.Link.FromSettings;

/// <summary>
/// Downloads and installs the version found. Tack answers with the status it
/// ends in (<see cref="FromTack.UpdateAnswer"/>) if it is still there to: when
/// the install starts, Tack quits for the installer, and the pipe closing
/// closes Settings.
/// </summary>
/// <param name="Ask">This question's number, which the answer carries back.</param>
public sealed record InstallUpdate(int Ask) : LinkMessage;
