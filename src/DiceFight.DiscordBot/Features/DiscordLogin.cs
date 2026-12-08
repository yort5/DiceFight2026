using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DiceFight.DiscordBot.Features;

// "Verify with Discord" for /introduce (2026-12-08, user: "let's make
// /introduce work with Discord"). Bots can't see a member's email, but a
// "log in with Discord" link with the `email` scope can: the member
// approves sharing it, Discord sends them back to this site
// (/discord/<bot>/verify), and the site trades the one-time code for their
// account's id, email, and whether Discord has verified that email.
//
// Per bot: the application's OAuth2 client secret (DiscordBots__<bot>__ClientSecret,
// never committed), the site's address ("PublicUrl"), and the redirect
// <PublicUrl>/discord/<bot>/verify added under OAuth2 -> Redirects in the
// Discord Developer Portal.
public static class DiscordLogin
{
    public static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(30);

    public static string RedirectUri(string publicUrl, string botName) =>
        $"{publicUrl.TrimEnd('/')}/discord/{Uri.EscapeDataString(botName)}/verify";

    public static string AuthorizeUrl(ulong clientId, string redirectUri, string state) =>
        "https://discord.com/oauth2/authorize" +
        $"?client_id={clientId}&response_type=code&scope=identify%20email" +
        $"&redirect_uri={Uri.EscapeDataString(redirectUri)}&state={Uri.EscapeDataString(state)}";

    // Who asked, where, and until when - signed with a key made from the
    // client secret, so the link can't be forged or reused for someone else,
    // and it survives a restart (each deploy is one).
    public static string SignState(string secret, string botName, ulong guildId, ulong userId, DateTimeOffset expires)
    {
        var payload = $"{botName}|{guildId}|{userId}|{expires.ToUnixTimeSeconds()}";
        return Base64Url(Encoding.UTF8.GetBytes(payload)) + "." + Base64Url(Mac(secret, payload));
    }

    public sealed record LoginState(string BotName, ulong GuildId, ulong UserId);

    // The state, if it's genuine, for this bot, and not expired.
    public static LoginState? ReadState(string secret, string botName, string? state, DateTimeOffset now)
    {
        if (state?.Split('.') is not [var body, var mac]) return null;
        string payload;
        byte[] given;
        try
        {
            payload = Encoding.UTF8.GetString(FromBase64Url(body));
            given = FromBase64Url(mac);
        }
        catch (FormatException)
        {
            return null;
        }
        if (!CryptographicOperations.FixedTimeEquals(given, Mac(secret, payload))) return null;
        if (payload.Split('|') is not [var bot, var guild, var user, var expires]
            || bot != botName
            || !ulong.TryParse(guild, out var guildId) || !ulong.TryParse(user, out var userId)
            || !long.TryParse(expires, out var until) || now.ToUnixTimeSeconds() > until)
            return null;
        return new LoginState(bot, guildId, userId);
    }

    private static byte[] Mac(string secret, string payload) =>
        HMACSHA256.HashData(SHA256.HashData(Encoding.UTF8.GetBytes("introduce-state:" + secret)), Encoding.UTF8.GetBytes(payload));

    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string text)
    {
        var s = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
    }

    // The account behind a one-time code from Discord's redirect.
    public sealed record Account(ulong Id, string Username, string? Email, bool EmailVerified);

    public static async Task<Account> ExchangeAsync(HttpClient http, ulong clientId, string clientSecret, string redirectUri, string code, CancellationToken cancel = default)
    {
        using var tokenResponse = await http.PostAsync("https://discord.com/api/v10/oauth2/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = clientId.ToString(),
            ["client_secret"] = clientSecret,
        }), cancel);
        if (!tokenResponse.IsSuccessStatusCode)
            throw new DiscordLoginException($"Discord refused the sign-in code ({(int)tokenResponse.StatusCode}): {await tokenResponse.Content.ReadAsStringAsync(cancel)}");
        using var token = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(cancel));
        var accessToken = token.RootElement.GetProperty("access_token").GetString();

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://discord.com/api/v10/users/@me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var meResponse = await http.SendAsync(request, cancel);
        if (!meResponse.IsSuccessStatusCode)
            throw new DiscordLoginException($"Discord wouldn't say who signed in ({(int)meResponse.StatusCode}).");
        using var me = JsonDocument.Parse(await meResponse.Content.ReadAsStringAsync(cancel));
        var root = me.RootElement;
        return new Account(
            ulong.Parse(root.GetProperty("id").GetString()!),
            root.TryGetProperty("username", out var name) ? name.GetString() ?? "" : "",
            root.TryGetProperty("email", out var email) && email.ValueKind == JsonValueKind.String ? email.GetString() : null,
            root.TryGetProperty("verified", out var verified) && verified.ValueKind == JsonValueKind.True);
    }
}

public sealed class DiscordLoginException(string message) : Exception(message);

// What the verify page shows.
public sealed record LoginPage(bool Success, string Title, string Message);
