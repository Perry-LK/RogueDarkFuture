using System.Text.Json;

namespace FutureDark.Rules;

/// <summary>Cumulative XP opens card and doctrine packs for future runs. Every leader is playable from the start.</summary>
public static class Unlocks
{
    public const int MaxTier = 4;
    public static readonly int[] Thresholds = [0, 60, 140, 240, 360];
    public static readonly string[] Names = ["Street cell", "Disruption", "Escalation", "Formations", "Logistics"];

    public static int Tier(int xp) => Thresholds.Count(t => xp >= t) - 1;

    /// <summary>The reward pool for one faction: shared cards plus its own, up to the given tier.</summary>
    public static IReadOnlyList<CardDef> Cards(int tier, FactionId faction)
        => Content.Cards.Where(c => c.Tier <= tier && (c.Faction is null || c.Faction == faction)).ToArray();

    public static IReadOnlyList<DoctrineDef> Doctrines(int tier, FactionId faction)
        => Content.Doctrines.Where(d => d.Tier <= tier && (d.Faction is null || d.Faction == faction)).ToArray();

    /// <summary>Everything a tier adds across all factions, for the collection screen.</summary>
    public static IReadOnlyList<CardDef> Pack(int tier) => Content.Cards.Where(c => c.Tier == tier).ToArray();
}

public sealed record LeaderRecord(int Runs = 0, int Victories = 0, int BestDistricts = 0);

public sealed record ProgressProfile
{
    public const int CurrentVersion = 2;

    public int Version { get; init; } = CurrentVersion;
    public int Experience { get; init; }
    public string[] AwardedRuns { get; init; } = [];
    /// <summary>Per-faction history shown on the leader select screen, keyed by <see cref="FactionId"/> name.</summary>
    public Dictionary<string, LeaderRecord> Leaders { get; init; } = new();
    public int Tier => Unlocks.Tier(Experience);

    public LeaderRecord Record(FactionId faction) => Leaders.GetValueOrDefault(faction.ToString()) ?? new LeaderRecord();

    public void Validate()
    {
        if (Version is < 1 or > CurrentVersion || Experience < 0 || AwardedRuns is null || Leaders is null ||
            AwardedRuns.Any(id => !Guid.TryParseExact(id, "N", out _)) || AwardedRuns.Distinct().Count() != AwardedRuns.Length ||
            Leaders.Any(pair => !Enum.TryParse<FactionId>(pair.Key, out _) || pair.Value is null ||
                pair.Value.Runs < 0 || pair.Value.Victories < 0 || pair.Value.BestDistricts is < 0 or > RunState.MainActCount))
            throw new InvalidDataException("Unlock profile is invalid or unsupported.");
    }
}

public sealed class ProgressStore(string path)
{
    public ProgressProfile Load()
    {
        if (!File.Exists(path)) return new();
        var profile = JsonSerializer.Deserialize<ProgressProfile>(File.ReadAllText(path)) ?? throw new InvalidDataException("Unlock profile is empty.");
        profile.Validate();
        return profile with { Version = ProgressProfile.CurrentVersion };
    }

    /// <summary>Settles a finished run exactly once: XP and the leader's record.</summary>
    public (ProgressProfile Profile, int Earned) Award(RunState run)
    {
        if (run.Screen is not (RunScreen.Complete or RunScreen.Defeat) && run.Battle?.Phase != Phase.Defeat)
            throw new InvalidOperationException("Only a completed or defeated run earns XP.");
        var profile = Load();
        if (profile.AwardedRuns.Contains(run.RunId)) return (profile, 0);
        bool won = run.Screen == RunScreen.Complete;
        int earned = Math.Min(160, run.Victories * 8 + run.CompletedActs.Count * 18 + (won ? 40 : 0));
        var record = profile.Record(run.Faction.Id);
        var leaders = new Dictionary<string, LeaderRecord>(profile.Leaders)
        {
            [run.Faction.Id.ToString()] = new(record.Runs + 1, record.Victories + (won ? 1 : 0), Math.Max(record.BestDistricts, run.CompletedActs.Count))
        };
        profile = profile with { Experience = checked(profile.Experience + earned), AwardedRuns = [.. profile.AwardedRuns, run.RunId], Leaders = leaders };
        AtomicJson.Write(path, profile);
        return (profile, earned);
    }
}
