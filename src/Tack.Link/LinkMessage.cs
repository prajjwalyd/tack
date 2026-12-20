using System.Text.Json.Serialization;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Link;

/// <summary>
/// One message on the pipe between Tack and Settings, written as JSON whose
/// "kind" names the message. Settings sends the <see cref="FromSettings"/>
/// ones and Tack the <see cref="FromTack"/> ones. Only Tack changes anything:
/// Settings asks, and Tack applies, saves and tells.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(Hello), "hello")]
[JsonDerivedType(typeof(SetSwitch), "setSwitch")]
[JsonDerivedType(typeof(SetSpeed), "setSpeed")]
[JsonDerivedType(typeof(SetBoardSize), "setBoardSize")]
[JsonDerivedType(typeof(SetFelt), "setFelt")]
[JsonDerivedType(typeof(SetFrame), "setFrame")]
[JsonDerivedType(typeof(SetPaper), "setPaper")]
[JsonDerivedType(typeof(ResetAppearance), "resetAppearance")]
[JsonDerivedType(typeof(ForgetDevice), "forgetDevice")]
[JsonDerivedType(typeof(SetShortcuts), "setShortcuts")]
[JsonDerivedType(typeof(PauseShortcuts), "pauseShortcuts")]
[JsonDerivedType(typeof(HoldBoard), "holdBoard")]
[JsonDerivedType(typeof(AnswerDevice), "answerDevice")]
[JsonDerivedType(typeof(CheckForUpdate), "checkForUpdate")]
[JsonDerivedType(typeof(InstallUpdate), "installUpdate")]
[JsonDerivedType(typeof(Mismatch), "mismatch")]
[JsonDerivedType(typeof(Snapshot), "snapshot")]
[JsonDerivedType(typeof(SettingsChanged), "settingsChanged")]
[JsonDerivedType(typeof(PhoneChanged), "phoneChanged")]
[JsonDerivedType(typeof(UpdateChanged), "updateChanged")]
[JsonDerivedType(typeof(ShowPage), "showPage")]
[JsonDerivedType(typeof(CloseSettings), "close")]
[JsonDerivedType(typeof(ShortcutsAnswer), "shortcutsAnswer")]
[JsonDerivedType(typeof(DeviceAnswer), "deviceAnswer")]
[JsonDerivedType(typeof(UpdateAnswer), "updateAnswer")]
public abstract record LinkMessage;
