# Discord bots

One server process runs any number of Discord bots. A **feature** is the
command code (slash commands, their handling, any background work); a
**bot** is a token plus the list of features it runs. The same feature can
run in several bots.

| Feature id | Commands | What it does |
|---|---|---|
| `dicemasters` | `/card`, `/team` | Dice Masters card lookup and Teambuilder link preview |
| `radio` | none | Posts each new song a Live365 station plays to channels (from the church bot) |
| `members` | `/introduce`, `/verify`, `/whois` | Members give their real name (set as their nickname) and verify their email by signing in with Discord (or an emailed code), earning a role |
| `game-library` | `/games add · remove · list · available · borrow · return · mine · sell · unsell · forsale · scan`, and **Find board games** in a message's Apps menu | Board games the members own, to lend and sell; Claude reads the games in a photo |

## Adding a bot

1. In the [Discord developer portal](https://discord.com/developers/applications),
   create an application, add a Bot, and copy its token. Invite it with the
   `bot` and `applications.commands` scopes. It needs no privileged intents. The church bot
   (members) also needs the Manage Nicknames and Manage Roles permissions.
2. Add an entry under `DiscordBots` in `src/DiceFight.Api/appsettings.json`:

   ```json
   "boardgames": {
     "Features": [ "game-library" ],
     "GameLibrary": { "LibraryId": "boardgames", "ManagerRoleIds": [ 123456789012345678 ] }
   }
   ```

3. Set the token on the server - never in the repo - as
   `DiscordBots__boardgames__Token` (a Cloud Run environment variable, or
   better a Secret Manager secret exposed as that variable). A bot without a
   token is skipped.

Commands register everywhere the bot is installed, which Discord can take up
to an hour to show. While trying things out, add `"DevGuildId": <server id>`
to register in that one server instantly.

## Feature settings

- **radio** - `"Radio": { "PollSeconds": 65, "Stations": [ { "Name": "...", "Url": "https://api.live365.com/station/<id>", "Channels": [ <channel id> ] } ] }`
- **game-library** - `"GameLibrary": { "LibraryId": "...", "ManagerRoleIds": [ ... ], "ScanDailyLimit": 10 }`.
  Every game is one member's copy: they add it, can list it for sale, and
  answer borrow requests with the Lend / Not now buttons the bot posts
  (pinging them). The borrower or the owner marks it returned. Game names
  link to a BoardGameGeek search. Bots naming the same `LibraryId` share one
  library (default: the bot's name). Managers (Manage Server or a manager
  role) can remove anyone's game or listing and mark any loan returned.
  Libraries are saved in the game-records bucket as
  `discord/libraries/<id>.json`.

  **Photo scans:** `/games scan photo:` - or right-click a message with
  photos → Apps → **Find board games** - sends the photo(s) to Claude
  (`BoardGamePhotoReader.cs`), which lists the games it can see. Only the
  person who scanned sees the answer: each game, ticked if it's already
  on their list, with a menu to pick the ones to add and a one-click button
  for the ones Claude is sure of. Adding is announced in the channel.
  Each scan is a paid Claude API call (a few cents), so members get
  `ScanDailyLimit` a day (default 10; 0 = no limit; a failed scan doesn't
  count). Needs an Anthropic API key on the server as `ANTHROPIC_API_KEY`
  (or `Claude__ApiKey`), never in the repo; without one, scanning says it
  isn't set up. The model is `"Claude": { "Model": "claude-opus-5-5" }` at
  the top level of appsettings (shared by every bot). Set a monthly spend
  limit in the Anthropic Console too. Scans and today's counts are kept
  in memory: a restart only means an old scan's menu stops working.

- **members** - `"Members": { "VerifiedRoleId": <role id>, "ManagerRoleIds": [ ... ], "SetNickname": true, "ServerName": "...", "Smtp": { "Host": "smtp.gmail.com", "Port": 587, "UserName": "...", "From": "...", "FromName": "Barnabas" } }`.
  `/introduce` opens a form for a real name, which becomes their server
  nickname. Then **Verify with Discord** (`DiscordLogin.cs`): they approve
  sharing their Discord account's email, Discord sends them back to
  `<PublicUrl>/discord/<bot>/verify`, and that page records the email (only
  if Discord has verified it, and only for the account that ran
  `/introduce`) and gives them `VerifiedRoleId`; make private channels
  require that role. It needs, on the bot (not under Members):
  `"PublicUrl": "https://<the site>"` and the application's **OAuth2 client
  secret** as `DiscordBots__<bot>__ClientSecret` (Developer Portal → the
  app → OAuth2 → Client Secret; never in the repo), plus that page's
  address added under OAuth2 → **Redirects**, exactly
  `<PublicUrl>/discord/<bot>/verify`.

  Another address: with SMTP set up, **Use a different email** emails a
  6-digit code (15 minutes, 5 tries, one resend a minute), entered with
  **Enter code** or `/verify`. Without SMTP, they're told to ask the first
  manager role (or a server admin), who can just give them the role. Set
  the SMTP password on the server as
  `DiscordBots__<bot>__Members__Smtp__Password` (for Gmail, an
  [app password](https://myaccount.google.com/apppasswords)). With neither
  set up, `/introduce` only sets the nickname.

  `/whois` (Manage Nicknames, Manage Server or a manager role) shows what
  someone gave. The bot's role needs **Manage Nicknames** and **Manage
  Roles** and must sit above the members' roles and the verified role;
  Discord never lets a bot rename the server owner. Saved as
  `discord/members/<server id>.json` in the game-records bucket.

## Adding a feature

Implement `IBotFeature` (`BotFeature.cs`) in `Features/`, register it in
`DiscordBotsRegistration.AddDiscordBots`, and list its `Id` in a bot's
`Features`. Read settings from `bot.Settings.GetSection("<YourFeature>")`.

## Hosting

Each bot keeps a gateway connection open, and the radio polls between
requests, so Cloud Run must keep **one instance always on with CPU always
allocated** (`--min-instances=1 --max-instances=1 --no-cpu-throttling`).
