using System.Collections.Concurrent;

namespace DiceFight.DiscordBot.Features;

// The photo scans people have run (/games scan, "Find board games"): each
// scan's games, kept for a day so its "add these" menu still works, and
// how many scans each person has used today (each one is a paid Claude
// call). Kept in memory - a restart forgets both, which only means an old
// scan's menu stops working and today's count starts again.
public sealed class GamePhotoScans(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    public sealed class Scan
    {
        public required string Id { get; init; }
        public required ulong UserId { get; init; }
        public required string LibraryId { get; init; }
        public required PhotoScan Result { get; init; }
        public required DateTimeOffset Expires { get; init; }
        // Indexes into Result.Games already added (or found already on the list).
        public HashSet<int> Done { get; } = [];

        public IEnumerable<int> Open => Enumerable.Range(0, Result.Games.Count).Where(i => !Done.Contains(i));
    }

    private readonly ConcurrentDictionary<string, Scan> _scans = new();
    private readonly Dictionary<ulong, int> _used = [];
    private DateOnly _usedDay;
    private readonly Lock _usedLock = new();

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    // Takes one of today's scans for the person; false when they're used up.
    // A limit of 0 or less means no limit.
    public bool TryUse(ulong userId, int dailyLimit, out int left)
    {
        lock (_usedLock)
        {
            if (_usedDay != Today) { _used.Clear(); _usedDay = Today; }
            var used = _used.GetValueOrDefault(userId);
            if (dailyLimit > 0 && used >= dailyLimit)
            {
                left = 0;
                return false;
            }
            _used[userId] = used + 1;
            left = dailyLimit > 0 ? dailyLimit - used - 1 : int.MaxValue;
            return true;
        }
    }

    // A scan that failed doesn't count.
    public void GiveBack(ulong userId)
    {
        lock (_usedLock)
            if (_usedDay == Today && _used.TryGetValue(userId, out var used) && used > 0)
                _used[userId] = used - 1;
    }

    public Scan Start(ulong userId, string libraryId, PhotoScan result)
    {
        var now = clock.GetUtcNow();
        foreach (var (id, old) in _scans)
            if (old.Expires <= now) _scans.TryRemove(id, out _);
        var scan = new Scan
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            UserId = userId,
            LibraryId = libraryId,
            Result = result,
            Expires = now + Lifetime,
        };
        _scans[scan.Id] = scan;
        return scan;
    }

    // The scan, if it's still around and it's theirs.
    public Scan? Find(string id, ulong userId) =>
        _scans.TryGetValue(id, out var scan) && scan.UserId == userId && scan.Expires > clock.GetUtcNow() ? scan : null;
}
