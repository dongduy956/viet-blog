using System.Text.Json;
using Contracts.Events;

namespace Tests;

public class mail_event_contract_test
{
    [Theory]
    [InlineData("""{"Position":1}""", 0L, 1)]
    [InlineData("""{"BroadcastId":42}""", 42L, 0)]
    public void missing_broadcast_fields_deserialize_as_zero(string json, long broadcastId, int position)
    {
        var mail = JsonSerializer.Deserialize<BroadcastMailData>(json)!;
        var telegram = JsonSerializer.Deserialize<TelegramEvent>(json)!;
        Assert.Equal((broadcastId, position), (mail.BroadcastId, mail.Position));
        Assert.Equal((broadcastId, position), (telegram.BroadcastId, telegram.Position));
    }

    public static TheoryData<string, MailEventData> Payloads => new()
    {
        {
            MailEventActions.LoginOtp,
            new LoginOtpMailData("123456", DateTime.UnixEpoch.AddMinutes(10), 10)
        },
        {
            MailEventActions.ResetPassword,
            new ResetPasswordMailData(
                "123456",
                "https://app.example/reset-password",
                DateTime.UnixEpoch.AddMinutes(10),
                10)
        },
        {
            MailEventActions.Broadcast,
            new BroadcastMailData("Subject", "<p>Content</p>", 42L, 1, "Content")
        }
    };

    [Theory]
    [MemberData(nameof(Payloads))]
    public void mail_event_data_round_trips_as_its_concrete_type(
        string action,
        MailEventData data)
    {
        var mailEvent = new MailEvent(
            "event-1",
            action,
            "recipient@example.com",
            "Recipient",
            DateTime.UnixEpoch,
            data);

        var json = JsonSerializer.Serialize(mailEvent);
        var result = JsonSerializer.Deserialize<MailEvent>(json);

        Assert.NotNull(result);
        Assert.Equal(data.GetType(), result.Data.GetType());
        Assert.Equal(data, result.Data);
    }

    [Fact]
    public void broadcast_payload_does_not_serialize_fields_from_other_mail_types()
    {
        var mailEvent = new MailEvent(
            "event-1",
            MailEventActions.Broadcast,
            "recipient@example.com",
            "Recipient",
            DateTime.UnixEpoch,
            new BroadcastMailData("Subject", "<p>Content</p>", 42L, 1));

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(mailEvent));
        var data = json.RootElement.GetProperty(nameof(MailEvent.Data));

        Assert.Equal(MailEventActions.Broadcast, data.GetProperty("type").GetString());
        Assert.True(data.TryGetProperty(nameof(BroadcastMailData.Subject), out _));
        Assert.False(data.TryGetProperty(nameof(ResetPasswordMailData.ResetCode), out _));
        Assert.False(data.TryGetProperty(nameof(ResetPasswordMailData.ResetUrl), out _));
    }
}
