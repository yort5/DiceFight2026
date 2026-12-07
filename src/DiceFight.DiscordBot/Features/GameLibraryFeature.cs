using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DiceFight.DiscordBot.Features;

// "game-library": the members' own board games, to lend and sell
// (GameLibrary). One /games command:
//
//   add, remove      a game of yours (remove: sold or gone)
//   list, available  everyone's games / the ones not out on loan
//   borrow           asks the owner, who gets Lend and Decline buttons
//   return           the borrower or the owner marks it back home
//   mine             your games, loans and open requests
//   sell, unsell     list one of yours for sale / take the listing down
//   forsale          everything for sale
//   scan photo       Claude finds the games in a photo; you pick yours to add
//
// and "Find board games" in a message's Apps menu, which scans the photos
// in that message (BoardGamePhotoReader; it needs a Claude API key).
//
//   "GameLibrary": { "LibraryId": "boardgames", "ManagerRoleIds": [ 1234567890 ], "ScanDailyLimit": 10 }
//
// LibraryId picks the library - two bots naming the same id share it; it
// defaults to the bot's name. A manager (Manage Server, or one of
// ManagerRoleIds) can remove anyone's game or listing and mark any loan
// returned, for tidying up after someone leaves.
public sealed class GameLibraryFeature(
    GameLibraryStore libraries,
    IBoardGamePhotoReader photoReader,
    GamePhotoScans scans,
    IHttpClientFactory http) : IBotFeature
{
    public const string FeatureId = "game-library";
    private const string CommandName = "games";
    public const string ScanMenuName = "Find board games";
    // What Claude sees at most: its high-resolution limit on the long edge,
    // and 5 MB a photo. A message can carry up to 10 photos; 4 is plenty.
    private const int MaxEdge = 2576;
    private const int MaxBytes = 5 * 1024 * 1024;
    private const int MaxPhotos = 4;
    private static readonly string[] PhotoTypes = ["image/jpeg", "image/png", "image/gif", "image/webp"];

    public sealed class Settings
    {
        public string? LibraryId { get; set; }
        public List<ulong> ManagerRoleIds { get; set; } = [];
        // Photo scans a member can run a day (each is a paid Claude call); 0: no limit.
        public int ScanDailyLimit { get; set; } = 10;
    }

    public string Id => FeatureId;

    public IReadOnlyList<SlashCommandProperties> BuildCommands(BotContext bot) =>
    [
        new SlashCommandBuilder()
            .WithName(CommandName)
            .WithDescription("Board games the members own - to borrow, lend and sell")
            .WithContextTypes(InteractionContextType.Guild)
            .AddOption(Sub("add", "Add a board game you own")
                .AddOption("game", ApplicationCommandOptionType.String, "The game's name", isRequired: true)
                .AddOption("notes", ApplicationCommandOptionType.String, "Expansions, condition, ...", isRequired: false))
            .AddOption(Sub("remove", "Take one of your games off the list").AddOption(GameOption()))
            .AddOption(Sub("list", "Every game people own")
                .AddOption("search", ApplicationCommandOptionType.String, "Only names containing this", isRequired: false))
            .AddOption(Sub("available", "Games that aren't out on loan")
                .AddOption("search", ApplicationCommandOptionType.String, "Only names containing this", isRequired: false))
            .AddOption(Sub("borrow", "Ask to borrow someone's game").AddOption(GameOption()))
            .AddOption(Sub("return", "Mark a borrowed game as returned").AddOption(GameOption()))
            .AddOption(Sub("mine", "Your games, what you've borrowed, and your requests"))
            .AddOption(Sub("sell", "List one of your games for sale").AddOption(GameOption())
                .AddOption("price", ApplicationCommandOptionType.String, "e.g. $25, or make an offer", isRequired: false)
                .AddOption("notes", ApplicationCommandOptionType.String, "Condition, pickup, ...", isRequired: false))
            .AddOption(Sub("unsell", "Take one of your games off sale").AddOption(GameOption()))
            .AddOption(Sub("forsale", "Games people are selling"))
            .AddOption(Sub("scan", "Find the board games in a photo, and add yours to the list")
                .AddOption("photo", ApplicationCommandOptionType.Attachment, "A photo of your games - a shelf, a stack", isRequired: true))
            .Build(),
    ];

    public IReadOnlyList<MessageCommandProperties> BuildMessageCommands(BotContext bot) =>
    [
        new MessageCommandBuilder().WithName(ScanMenuName).WithContextTypes(InteractionContextType.Guild).Build(),
    ];

    private static SlashCommandOptionBuilder Sub(string name, string description) =>
        new SlashCommandOptionBuilder().WithName(name).WithDescription(description).WithType(ApplicationCommandOptionType.SubCommand);

    private static SlashCommandOptionBuilder GameOption() =>
        new SlashCommandOptionBuilder().WithName("game").WithDescription("The game")
            .WithType(ApplicationCommandOptionType.String).WithRequired(true).WithAutocomplete(true);

    private static Settings Read(BotContext bot) => bot.Settings.GetSection("GameLibrary").Get<Settings>() ?? new Settings();

    public static string LibraryId(BotContext bot) => Read(bot).LibraryId is { Length: > 0 } id ? id : bot.Name;

    private static GameLibrary.Member Member(IUser user) =>
        new(user.Id, (user as SocketGuildUser)?.DisplayName ?? user.GlobalName ?? user.Username);

    public async Task HandleAsync(SocketSlashCommand command, BotContext bot)
    {
        var sub = command.Data.Options.First();
        string? Option(string name) => sub.Options.FirstOrDefault(o => o.Name == name)?.Value as string;
        var who = Member(command.User);
        var manager = IsManager(command.User, Read(bot));
        var now = DateTime.UtcNow;
        var library = LibraryId(bot);

        switch (sub.Name)
        {
            case "scan":
                var photo = sub.Options.FirstOrDefault(o => o.Name == "photo")?.Value as IAttachment;
                await ScanAsync(command, photo is null ? [] : [photo], bot);
                break;
            case "list":
                await RespondList(command, "Everyone's board games", GameLibrary.View.All, Option("search"), library, "No games yet - add yours with `/games add`.");
                break;
            case "available":
                await RespondList(command, "Board games on the shelf", GameLibrary.View.Available, Option("search"), library, "Nothing available right now.");
                break;
            case "forsale":
                await RespondList(command, "Board games for sale", GameLibrary.View.ForSale, null, library, "Nothing for sale right now - list yours with `/games sell`.");
                break;
            case "mine":
                var sections = await libraries.UseAsync(library, l => (l.Mine(who.UserId), false));
                var embed = new EmbedBuilder().WithTitle("Your board games");
                foreach (var (heading, lines) in sections)
                    embed.AddField(heading, lines.Count == 0 ? "-" : Fit(lines, 1000));
                await command.RespondAsync(embed: embed.Build(), ephemeral: true);
                break;
            case "add":
                await Reply(command, await libraries.ChangeAsync(library, l => l.Add(Option("game")!, Option("notes"), who, now)));
                break;
            case "remove":
                await Reply(command, await libraries.ChangeAsync(library, l => l.Remove(Option("game")!, who, manager)));
                break;
            case "return":
                await Reply(command, await libraries.ChangeAsync(library, l => l.Return(Option("game")!, who, manager)));
                break;
            case "sell":
                await Reply(command, await libraries.ChangeAsync(library, l => l.Sell(Option("game")!, Option("price"), Option("notes"), who, now)));
                break;
            case "unsell":
                await Reply(command, await libraries.ChangeAsync(library, l => l.Unsell(Option("game")!, who, manager)));
                break;
            case "borrow":
                var asked = await libraries.ChangeAsync(library, l => l.RequestBorrow(Option("game")!, who, now));
                if (!asked.Changed || asked.Game is not { } game)
                {
                    await command.RespondAsync(asked.Message, ephemeral: true);
                    break;
                }
                // Out in the channel, pinging the owner, who answers with a button.
                await command.RespondAsync($"<@{game.Owner.UserId}>, {asked.Message}",
                    allowedMentions: new AllowedMentions { UserIds = [game.Owner.UserId] },
                    components: new ComponentBuilder()
                        .WithButton("Lend it", $"{CommandName}:lend:{game.Id}:{who.UserId}", ButtonStyle.Success)
                        .WithButton("Not now", $"{CommandName}:decline:{game.Id}:{who.UserId}", ButtonStyle.Secondary)
                        .Build());
                break;
        }
    }

    // "Find board games" on a message: its photos.
    public Task MessageCommandAsync(SocketMessageCommand command, BotContext bot) =>
        ScanAsync(command, command.Data.Message.Attachments, bot);

    // Lend / Not now, on a borrow request. Only the owner's press counts.
    // Or "Add the ones it's sure of", on a scan.
    public async Task ButtonAsync(SocketMessageComponent button, BotContext bot)
    {
        var parts = button.Data.CustomId.Split(':');
        if (parts is [_, "scanall", var allId])
        {
            await AddFromScanAsync(button, allId, scan => scan.Open.Where(i => scan.Result.Games[i].Sure).ToList());
            return;
        }
        if (parts.Length != 4 || !ulong.TryParse(parts[3], out var requesterId)) return;
        var who = Member(button.User);
        var outcome = await libraries.ChangeAsync(LibraryId(bot), l => parts[1] switch
        {
            "lend" => l.Lend(parts[2], requesterId, who, DateTime.UtcNow),
            "decline" => l.Decline(parts[2], requesterId, who),
            _ => GameLibrary.Outcome.No("That button doesn't do anything any more."),
        });
        if (!outcome.Changed)
        {
            await button.RespondAsync(outcome.Message, ephemeral: true);
            return;
        }
        // Answered: the request message becomes the answer, buttons gone, and the borrower is pinged.
        await button.UpdateAsync(m =>
        {
            m.Content = $"<@{requesterId}>, {outcome.Message}";
            m.Components = new ComponentBuilder().Build();
            m.AllowedMentions = new AllowedMentions { UserIds = [requesterId] };
        });
    }

    // The games picked from a scan's menu.
    public async Task SelectMenuAsync(SocketMessageComponent menu, BotContext bot)
    {
        if (menu.Data.CustomId.Split(':') is not [_, "scanpick", var scanId]) return;
        await AddFromScanAsync(menu, scanId, _ => menu.Data.Values.Select(v => int.TryParse(v, out var i) ? i : -1).ToList());
    }

    // ---- Photo scans ----

    private async Task ScanAsync(SocketInteraction interaction, IEnumerable<IAttachment> attachments, BotContext bot)
    {
        var photos = attachments.Where(IsPhoto).Take(MaxPhotos).ToList();
        if (photos.Count == 0)
        {
            await interaction.RespondAsync("There's no photo there to look at.", ephemeral: true);
            return;
        }
        if (!photoReader.Configured)
        {
            await interaction.RespondAsync("Photo scanning isn't set up yet - the server needs a Claude API key.", ephemeral: true);
            return;
        }
        var settings = Read(bot);
        var user = interaction.User;
        if (!scans.TryUse(user.Id, settings.ScanDailyLimit, out var left))
        {
            await interaction.RespondAsync($"You've used today's {settings.ScanDailyLimit} photo scans - try again tomorrow.", ephemeral: true);
            return;
        }

        // Claude takes longer than Discord's 3 seconds: "thinking..." first.
        await interaction.DeferAsync(ephemeral: true);
        PhotoScan result;
        try
        {
            var images = new List<PhotoImage>();
            foreach (var photo in photos) images.Add(await DownloadAsync(photo));
            result = await photoReader.ReadAsync(images);
        }
        catch (PhotoScanException ex)
        {
            scans.GiveBack(user.Id);
            await interaction.FollowupAsync(ex.Message, ephemeral: true);
            return;
        }
        catch (Exception ex)
        {
            scans.GiveBack(user.Id);
            bot.Logger.LogError(ex, "Bot {Bot}: photo scan failed", bot.Name);
            await interaction.FollowupAsync("Couldn't read that photo just now - try again in a bit.", ephemeral: true);
            return;
        }

        var library = LibraryId(bot);
        var scan = scans.Start(user.Id, library, result);
        var owned = await OwnedNamesAsync(library, user.Id);
        lock (scan.Done)
            for (var i = 0; i < result.Games.Count; i++)
                if (owned.Contains(result.Games[i].Title)) scan.Done.Add(i);
        var (embed, components) = ScanMessage(scan, owned, left);
        await interaction.FollowupAsync(embed: embed, components: components, ephemeral: true);
    }

    private async Task AddFromScanAsync(SocketMessageComponent component, string scanId, Func<GamePhotoScans.Scan, List<int>> pick)
    {
        if (scans.Find(scanId, component.User.Id) is not { } scan)
        {
            await component.RespondAsync("That scan has expired - scan the photo again.", ephemeral: true);
            return;
        }
        List<int> picked;
        lock (scan.Done) picked = pick(scan).Where(i => i >= 0 && i < scan.Result.Games.Count && !scan.Done.Contains(i)).Distinct().ToList();
        var who = Member(component.User);
        var now = DateTime.UtcNow;
        var added = await libraries.UseAsync(scan.LibraryId, l =>
        {
            var names = new List<string>();
            foreach (var i in picked)
                if (l.Add(scan.Result.Games[i].Title, null, who, now) is { Changed: true, Game: { } game })
                    names.Add(game.Name);
            return (names, names.Count > 0);
        });
        lock (scan.Done) scan.Done.UnionWith(picked);

        var owned = await OwnedNamesAsync(scan.LibraryId, who.UserId);
        var (embed, components) = ScanMessage(scan, owned, null);
        await component.UpdateAsync(m =>
        {
            m.Embed = embed;
            m.Components = components;
        });
        if (added.Count > 0)
            await component.FollowupAsync($"{who.Name} added {string.Join(", ", added.Select(n => $"**{n}**"))} to the list.",
                allowedMentions: AllowedMentions.None);
    }

    private Task<HashSet<string>> OwnedNamesAsync(string library, ulong userId) =>
        libraries.UseAsync(library, l => (l.OwnedBy(userId).Select(g => g.Name).ToHashSet(StringComparer.OrdinalIgnoreCase), false));

    // The scan's answer: every game seen, ticked once it's on your list, and
    // a menu (plus a one-click button for the sure ones) for the rest.
    public static (Embed Embed, MessageComponent Components) ScanMessage(GamePhotoScans.Scan scan, IReadOnlySet<string> owned, int? scansLeft)
    {
        var games = scan.Result.Games;
        var lines = games.Select(g =>
        {
            var line = $"• **{g.Title}**";
            if (!string.IsNullOrWhiteSpace(g.Where)) line += $" - {g.Where}";
            if (owned.Contains(g.Title)) line += " ✅";
            else if (!g.Sure) line += " *(not sure)*";
            return line;
        }).ToList();
        var embed = new EmbedBuilder()
            .WithTitle(games.Count == 0 ? "No board games found" : $"Board games in your photo ({games.Count})")
            .WithDescription(games.Count == 0 ? (scan.Result.Note ?? "Claude couldn't find any board games there.") : Fit(lines, 3800));
        if (scan.Result.Unreadable.Count > 0)
            embed.AddField("Couldn't make out", Fit(scan.Result.Unreadable.Select(u => "• " + u).ToList(), 1000));

        List<int> open;
        lock (scan.Done) open = scan.Open.Where(i => !owned.Contains(games[i].Title)).ToList();
        var footer = new List<string>();
        if (games.Count > 0 && scan.Result.Note is { } note) footer.Add(note);
        footer.Add(open.Count > 0 ? "Pick the ones you own to add them to the list. ✅ = on your list." : games.Count > 0 ? "✅ = on your list." : "Try a closer or brighter photo.");
        if (scansLeft is { } left and < int.MaxValue) footer.Add($"{left} scan{(left == 1 ? "" : "s")} left today.");
        embed.WithFooter(Truncate(string.Join(" ", footer), 2000));

        var components = new ComponentBuilder();
        if (open.Count > 0)
        {
            var shown = open.Take(25).ToList();
            var menu = new SelectMenuBuilder()
                .WithCustomId($"{CommandName}:scanpick:{scan.Id}")
                .WithPlaceholder(open.Count > 25 ? "Choose games to add (first 25)" : "Choose games to add")
                .WithMinValues(1)
                .WithMaxValues(shown.Count);
            foreach (var i in shown)
            {
                var g = games[i];
                var description = g.Sure ? g.Where : $"not sure - {g.Where}".TrimEnd(' ', '-');
                menu.AddOption(Truncate(g.Title, 100), i.ToString(), string.IsNullOrWhiteSpace(description) ? null : Truncate(description, 100));
            }
            components.WithSelectMenu(menu);
            var sure = open.Count(i => games[i].Sure);
            if (sure > 0)
                components.WithButton(sure == open.Count ? $"Add all {sure}" : $"Add the {sure} it's sure of",
                    $"{CommandName}:scanall:{scan.Id}", ButtonStyle.Success, row: 1);
        }
        return (embed.Build(), components.Build());
    }

    private static bool IsPhoto(IAttachment a) =>
        a.ContentType is { } type ? type.StartsWith("image/", StringComparison.OrdinalIgnoreCase) : a.Width is not null;

    // The photo, shrunk by Discord's media proxy when it's bigger than Claude
    // can use (phone photos usually are), so it also fits the 5 MB limit.
    private async Task<PhotoImage> DownloadAsync(IAttachment photo)
    {
        var url = photo.Url;
        if (photo is { Width: int w, Height: int h } && Math.Max(w, h) > MaxEdge && !string.IsNullOrEmpty(photo.ProxyUrl))
        {
            var scale = (double)MaxEdge / Math.Max(w, h);
            url = $"{photo.ProxyUrl}{(photo.ProxyUrl.Contains('?') ? '&' : '?')}width={(int)(w * scale)}&height={(int)(h * scale)}";
        }
        var client = http.CreateClient();
        using var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var type = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? photo.ContentType ?? "";
        if (!PhotoTypes.Contains(type))
            throw new PhotoScanException($"{photo.Filename} isn't a photo type Claude can read (JPEG, PNG, GIF or WebP).");
        var data = await response.Content.ReadAsByteArrayAsync();
        if (data.Length > MaxBytes)
            throw new PhotoScanException($"{photo.Filename} is too big to send (5 MB at most) - try a smaller photo.");
        return new PhotoImage(data, type);
    }

    public async Task AutocompleteAsync(SocketAutocompleteInteraction interaction, BotContext bot)
    {
        var typed = (interaction.Data.Current.Value as string ?? "").Trim();
        var sub = interaction.Data.Options.FirstOrDefault()?.Name;
        var userId = interaction.User.Id;
        var manager = IsManager(interaction.User, Read(bot));
        var choices = await libraries.UseAsync(LibraryId(bot), l => (l.Games
            .Where(g => g.Name.Contains(typed, StringComparison.OrdinalIgnoreCase))
            .Where(g => sub switch
            {
                "borrow" => g.Owner.UserId != userId && g.Loan is null,
                "return" => g.Loan is { } loan && (loan.Borrower.UserId == userId || g.Owner.UserId == userId || manager),
                "remove" => g.Owner.UserId == userId || manager,
                "sell" => g.Owner.UserId == userId,
                "unsell" => g.Sale is not null && (g.Owner.UserId == userId || manager),
                _ => true,
            })
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Take(25)
            .Select(g => new AutocompleteResult(Truncate($"{g.Name} ({g.Owner.Name})", 100), g.Id))
            .ToList(), false));
        await interaction.RespondAsync(choices);
    }

    private async Task RespondList(SocketSlashCommand command, string title, GameLibrary.View view, string? search, string library, string empty)
    {
        var lines = await libraries.UseAsync(library, l => (l.Lines(view, search), false));
        var description = lines.Count == 0 ? (search is null ? empty : $"Nothing matching \"{search}\".") : Fit(lines, 4000);
        var embed = new EmbedBuilder().WithTitle(search is null ? title : $"{title} matching \"{search}\"").WithDescription(description);
        if (!libraries.Durable) embed.WithFooter("Not saved anywhere yet - this list resets when the server restarts.");
        await command.RespondAsync(embed: embed.Build());
    }

    // Changes are announced in the channel; refusals only to the person.
    private static Task Reply(SocketSlashCommand command, GameLibrary.Outcome outcome) =>
        command.RespondAsync(outcome.Message, ephemeral: !outcome.Changed, allowedMentions: AllowedMentions.None);

    private static bool IsManager(IUser user, Settings settings) =>
        user is SocketGuildUser member && (member.GuildPermissions.ManageGuild || member.Roles.Any(r => settings.ManagerRoleIds.Contains(r.Id)));

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    // Discord's limits: 4096 characters in a description, 1024 in a field.
    private static string Fit(IReadOnlyList<string> lines, int max)
    {
        var text = new System.Text.StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            if (text.Length + lines[i].Length + 40 > max)
            {
                text.Append($"...and {lines.Count - i} more - narrow it with `search:`");
                break;
            }
            text.AppendLine(lines[i]);
        }
        return text.ToString();
    }
}
