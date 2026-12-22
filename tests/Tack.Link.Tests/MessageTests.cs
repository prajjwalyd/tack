using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using Tack.Core.Appearance;
using Tack.Core.Phone;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Link.Tests;

public class MessageTests
{
    public static TheoryData<string, LinkMessage> Messages()
    {
        var data = new TheoryData<string, LinkMessage>();
        foreach (var message in Samples.All())
        {
            data.Add(message.GetType().Name, message);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void Every_message_comes_back_as_it_was_sent(string kind, LinkMessage message)
    {
        var frame = LinkFrames.Frame(message);
        var back = LinkFrames.Parse(frame.AsSpan(4));

        Assert.Equal(message.GetType(), back.GetType());
        // Records holding lists compare those by reference, so compare what goes on the wire.
        Assert.Equal(Encoding.UTF8.GetString(frame), Encoding.UTF8.GetString(LinkFrames.Frame(back)));
        Assert.NotEmpty(kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Settings_can_switch_automatic_pinning(bool on)
    {
        var message = new SetSwitch(SettingSwitch.PinCopies, on);
        Assert.Equal(message, LinkFrames.Parse(LinkFrames.Frame(message).AsSpan(4)));
    }

    [Fact]
    public void The_samples_cover_every_kind_of_message()
    {
        var kinds = typeof(LinkMessage).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(a => a.DerivedType).ToHashSet();
        var sampled = Samples.All().Select(m => m.GetType()).ToHashSet();

        Assert.Equal(kinds.OrderBy(t => t.Name), sampled.OrderBy(t => t.Name));
    }

    [Fact]
    public void Hello_and_mismatch_keep_the_shape_every_version_reads()
    {
        Assert.Equal("""{"kind":"hello","protocol":1,"processId":42}""", Json(new Hello(1, 42)));
        Assert.Equal("""{"kind":"mismatch","protocol":2}""", Json(new Mismatch(2)));
    }

    [Fact]
    public void Choices_are_written_as_board_json_and_a_trace_write_them()
    {
        Assert.Equal("""{"kind":"setFelt","felt":"#12ab9f"}""", Json(new SetFelt(Felt.Parse("#12AB9F"))));
        Assert.Equal("""{"kind":"setSpeed","speed":"Slow"}""", Json(new SetSpeed(RevealSpeed.Slow)));
        Assert.Equal("""{"kind":"setBoardSize","percent":85}""", Json(new SetBoardSize(85)));
        Assert.Equal("""{"kind":"setSwitch","which":"Phone","on":true}""", Json(new SetSwitch(SettingSwitch.Phone, true)));
    }

    [Fact]
    public void The_settings_arrive_whole()
    {
        var back = (SettingsChanged)RoundTrip(new SettingsChanged(Samples.View, Samples.Phone));

        Assert.Equal(Samples.Settings, back.Settings.Settings);
        Assert.Equal(Samples.View.Shortcuts, back.Settings.Shortcuts);
        Assert.False(back.Settings.Autostart);
        Assert.Equal(AutostartBlock.User, back.Settings.AutostartBlock);
    }

    [Fact]
    public void The_phone_board_arrives_without_its_qr_code()
    {
        var back = ((PhoneChanged)RoundTrip(new PhoneChanged(Samples.Phone))).Phone;

        Assert.DoesNotContain("qr", Json(new PhoneChanged(Samples.Phone)), StringComparison.OrdinalIgnoreCase);
        Assert.Null(back.Qr);
        Assert.Equal(Samples.Phone.Address, back.Address);
        Assert.Equal(NetBirdState.Connected, back.NetBird);
        Assert.Equal(Samples.Phone.Pending, back.Pending);
        Assert.Equal(Samples.Phone.Devices, back.Devices);
    }

    [Fact]
    public void An_answer_names_the_question_it_answers()
    {
        var back = RoundTrip(new UpdateAnswer(12, null));

        Assert.Equal(12, Assert.IsAssignableFrom<ILinkReply>(back).To);
        Assert.Null(((UpdateAnswer)back).Status);
    }

    static string Json(LinkMessage message) => Encoding.UTF8.GetString(LinkFrames.Frame(message).AsSpan(4));

    static LinkMessage RoundTrip(LinkMessage message) => LinkFrames.Parse(LinkFrames.Frame(message).AsSpan(4));
}
