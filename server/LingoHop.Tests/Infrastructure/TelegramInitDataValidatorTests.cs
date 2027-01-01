using System.Security.Cryptography;
using System.Text;
using LingoHop.Infrastructure.Telegram;
using Microsoft.Extensions.Options;

namespace LingoHop.Tests.Infrastructure;

public sealed class TelegramInitDataValidatorTests
{
    private const string BotToken = "123456:test-token-not-a-real-bot";
    private const string UserJson = """{"id":42,"first_name":"Alina","username":"alina","language_code":"en"}""";

    [Fact]
    public void A_payload_signed_by_telegram_identifies_the_user()
    {
        var result = Validate(Sign(Fields()));

        Assert.True(result.IsValid, result.Error);
        Assert.Equal(42, result.Identity?.TelegramUserId);
        Assert.Equal("Alina", result.Identity?.FirstName);
        Assert.Null(result.Identity?.StartParam);
    }

    [Fact]
    public void The_signature_field_and_the_start_param_are_covered_by_the_hash()
    {
        var fields = Fields();
        fields["signature"] = "ed25519-signature";
        fields["start_param"] = "friend_abc";

        Assert.Equal("friend_abc", Validate(Sign(fields)).Identity?.StartParam);
    }

    [Fact]
    public void A_changed_user_is_rejected()
    {
        var forged = Sign(Fields()).Replace("%3A42%2C", "%3A43%2C", StringComparison.Ordinal);

        Assert.Contains("%3A43%2C", forged, StringComparison.Ordinal);
        Assert.False(Validate(forged).IsValid);
    }

    [Fact]
    public void A_payload_signed_for_another_bot_is_rejected() =>
        Assert.False(Validate(Sign(Fields(), "999:other-bot")).IsValid);

    [Fact]
    public void A_payload_older_than_its_lifetime_is_rejected()
    {
        Assert.True(Validate(Sign(Fields(age: TimeSpan.FromHours(23)))).IsValid);
        Assert.False(Validate(Sign(Fields(age: TimeSpan.FromHours(25)))).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("user=%7B%7D")]
    [InlineData("auth_date=1&hash=not-hex")]
    public void Malformed_payloads_are_rejected(string? initData) => Assert.False(Validate(initData).IsValid);

    [Fact]
    public void Nothing_is_accepted_without_a_bot_token() =>
        Assert.False(Validate(Sign(Fields(), botToken: ""), botToken: "").IsValid);

    private static LingoHop.Application.Abstractions.Security.TelegramInitDataResult Validate(
        string? initData,
        string botToken = BotToken) =>
        new TelegramInitDataValidator(Options.Create(new TelegramOptions { BotToken = botToken })).Validate(initData);

    private static Dictionary<string, string> Fields(TimeSpan age = default) => new()
    {
        ["auth_date"] = (DateTimeOffset.UtcNow - age).ToUnixTimeSeconds().ToString(),
        ["query_id"] = "AAE",
        ["user"] = UserJson,
    };

    /// <summary>Signs the way Telegram documents it, independently of the code under test.</summary>
    private static string Sign(Dictionary<string, string> fields, string botToken = BotToken)
    {
        var checkString = string.Join(
            '\n',
            fields.OrderBy(field => field.Key, StringComparer.Ordinal).Select(field => $"{field.Key}={field.Value}"));
        var secret = HMACSHA256.HashData("WebAppData"u8, Encoding.UTF8.GetBytes(botToken));
        var hash = Convert.ToHexStringLower(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(checkString)));

        return string.Join('&', fields.Select(field => $"{field.Key}={Uri.EscapeDataString(field.Value)}"))
               + $"&hash={hash}";
    }
}
