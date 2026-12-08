using System.Net;
using DiceFight.DiscordBot;
using DiceFight.DiscordBot.Features;
using Microsoft.AspNetCore.Mvc;

namespace DiceFight.Api.Controllers;

// Pages a Discord bot sends people to (2026-12-08). /discord/<bot>/verify
// is where Discord returns someone after "Verify with Discord" in
// /introduce (MembersFeature, DiscordLogin): it records their account's
// email and gives them the verified role, then says so.
[ApiController]
[Route("discord")]
public sealed class DiscordController(RunningBots bots) : ControllerBase
{
    [HttpGet("{bot}/verify")]
    public async Task<ContentResult> Verify(string bot, [FromQuery] string? code, [FromQuery] string? state,
        [FromQuery] string? error, CancellationToken cancel)
    {
        var host = bots.Find(bot);
        var members = host?.Features.OfType<MembersFeature>().FirstOrDefault();
        var page = host is null || members is null
            ? new LoginPage(false, "Not found", "That bot isn't running here.")
            : await members.CompleteDiscordLoginAsync(host.Context, code, state, error, cancel);
        return Page(page);
    }

    private static ContentResult Page(LoginPage page)
    {
        var title = WebUtility.HtmlEncode(page.Title);
        var message = WebUtility.HtmlEncode(page.Message);
        var mark = page.Success ? "✅" : "⚠️";
        var html = $$"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex">
            <title>{{title}}</title>
            <style>
              :root { color-scheme: light dark; --bg: #f4f5f7; --card: #fff; --text: #1f2328; --muted: #59636e; }
              @media (prefers-color-scheme: dark) { :root { --bg: #1e1f22; --card: #2b2d31; --text: #f2f3f5; --muted: #b5bac1; } }
              body { margin: 0; min-height: 100vh; display: grid; place-items: center; background: var(--bg); color: var(--text);
                     font: 16px/1.5 system-ui, -apple-system, "Segoe UI", sans-serif; }
              main { max-width: 26rem; margin: 1rem; padding: 2rem; background: var(--card); border-radius: 12px; text-align: center; }
              .mark { font-size: 2.5rem; } h1 { font-size: 1.4rem; margin: .5rem 0; } p { color: var(--muted); margin: 0; }
            </style>
            </head>
            <body><main><div class="mark">{{mark}}</div><h1>{{title}}</h1><p>{{message}}</p></main></body>
            </html>
            """;
        return new ContentResult { Content = html, ContentType = "text/html; charset=utf-8", StatusCode = page.Success ? 200 : 400 };
    }
}
