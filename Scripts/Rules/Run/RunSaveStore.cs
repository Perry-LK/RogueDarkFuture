using System.Text.Json;

namespace FutureDark.Rules;

public sealed record SavedCard(int Id, string DefinitionId, bool Upgraded);

/// <summary>A room-entrance checkpoint. Everything else about a run is regenerated from its seed.</summary>
public sealed record RunSnapshot
{
    public const int CurrentVersion = 3;

    public int Version { get; init; } = CurrentVersion;
    public FactionId Faction { get; init; }
    public int UnlockTier { get; init; }
    public string[] StoryFlags { get; init; } = [];
    public string RunId { get; init; } = "";
    public int Seed { get; init; }
    public int Act { get; init; }
    public int Hp { get; init; }
    public int Funds { get; init; }
    public RunScreen Screen { get; init; }
    public SavedCard[] Cards { get; init; } = [];
    public string[] Doctrines { get; init; } = [];
    public string[] Supplies { get; init; } = [];
    public string[] Completed { get; init; } = [];
    public int[] CompletedActs { get; init; } = [];
    public int Alert { get; init; }
    public string? Current { get; init; }
    public string? ReplaySite { get; init; }
    public int TotalCombos { get; init; }
    public int TotalEnemyCombos { get; init; }
    public int Victories { get; init; }
    public int Removals { get; init; }
    public int Refits { get; init; }
    public int DoctrinePicks { get; init; }

    public void Validate()
    {
        if (Version != CurrentVersion) throw new InvalidDataException($"Save is from an unsupported version ({Version}).");
        if (!Guid.TryParseExact(RunId, "N", out _) || !Enum.IsDefined(Faction) || Act is < 1 or > RunState.FinaleAct ||
            UnlockTier is < 0 or > Unlocks.MaxTier || Funds < 0 || Alert < 0 ||
            Screen is not (RunScreen.District or RunScreen.City or RunScreen.Doctrine) ||
            StoryFlags is null || Cards is null || Doctrines is null || Supplies is null || Completed is null || CompletedActs is null ||
            TotalCombos < 0 || TotalEnemyCombos < 0 || Victories < 0 || Removals < 0 || Refits < 0 || DoctrinePicks is < 0 or > 2)
            throw new InvalidDataException("Save data is invalid.");
        if (StoryFlags.Any(f => !Events.StoryFlags.Contains(f)) || StoryFlags.Distinct().Count() != StoryFlags.Length ||
            Cards.Length is < RunState.MinDeck or > 300 || Cards.Any(c => c is null || c.Id <= 0 || !Content.HasCard(c.DefinitionId)) ||
            Cards.Select(c => c.Id).Distinct().Count() != Cards.Length ||
            Cards.Any(c => Content.Card(c.DefinitionId).Faction is { } owner && owner != Faction) ||
            Doctrines.Distinct().Count() != Doctrines.Length ||
            Doctrines.Any(id => !Content.HasDoctrine(id) || (Content.Doctrine(id).Faction is { } owner && owner != Faction)) ||
            Supplies.Any(id => !Content.HasSupply(id)) ||
            CompletedActs.Any(a => a is < 1 or > RunState.MainActCount) || CompletedActs.Distinct().Count() != CompletedActs.Length ||
            (Screen == RunScreen.Doctrine && !CompletedActs.Contains(Act)))
            throw new InvalidDataException("Save contains invalid run content.");
        var stats = RunState.StatsFor(Faction, Doctrines, CompletedActs.Length);
        if (Hp <= 0 || Hp > Math.Max(1, RunState.BaseMaxHp + stats[Stat.MaxHp]) ||
            Supplies.Length > Math.Max(1, Combat.BaseSupplySlots + stats[Stat.SupplySlots]) ||
            Alert > Math.Max(3, District.BaseAlertCap + stats[Stat.AlertCap]))
            throw new InvalidDataException("Save exceeds this run's limits.");
        var district = District.Generate(Seed, Act);
        if (Completed.Any(id => district.Find(id) is null) || (Current is not null && district.Find(Current) is null) ||
            (ReplaySite is not null && (Screen != RunScreen.District || district.Find(ReplaySite) is null)))
            throw new InvalidDataException("Save contains an invalid operation.");
    }
}

public sealed record SaveEntry(string RunId, DateTime Modified, RunSnapshot? Snapshot, string? Error);

/// <summary>Up to three run slots, one JSON file per run id.</summary>
public sealed class RunSaveStore(string directory)
{
    public const int Slots = 3;

    private string PathFor(string runId)
    {
        if (!Guid.TryParseExact(runId, "N", out _)) throw new InvalidDataException("Invalid run identity.");
        return Path.Combine(directory, runId + ".json");
    }

    public void Save(RunState run)
    {
        var snapshot = run.SnapshotForSave();
        snapshot.Validate();
        Directory.CreateDirectory(directory);
        string path = PathFor(run.RunId);
        if (!File.Exists(path) && List().Count >= Slots)
            throw new InvalidOperationException("All three run slots are occupied. Abandon one before starting another.");
        AtomicJson.Write(path, snapshot);
    }

    public RunState Load(string runId)
    {
        var snapshot = JsonSerializer.Deserialize<RunSnapshot>(File.ReadAllText(PathFor(runId)), AtomicJson.Options)
            ?? throw new InvalidDataException("Save is empty.");
        if (snapshot.RunId != runId) throw new InvalidDataException("Save identity does not match its slot.");
        return RunState.Restore(snapshot);
    }

    public void Delete(string runId)
    {
        string path = PathFor(runId);
        if (File.Exists(path)) File.Delete(path);
    }

    public IReadOnlyList<SaveEntry> List()
    {
        if (!Directory.Exists(directory)) return [];
        var entries = new List<SaveEntry>();
        foreach (string path in Directory.EnumerateFiles(directory, "*.json"))
        {
            string id = Path.GetFileNameWithoutExtension(path);
            // Only run-id files are slots; a stray file must not occupy one it can never be abandoned from.
            if (!Guid.TryParseExact(id, "N", out _)) continue;
            try
            {
                var snapshot = JsonSerializer.Deserialize<RunSnapshot>(File.ReadAllText(path), AtomicJson.Options)
                    ?? throw new InvalidDataException("Save is empty.");
                snapshot.Validate();
                if (snapshot.RunId != id) throw new InvalidDataException("Mismatched save identity.");
                entries.Add(new SaveEntry(id, File.GetLastWriteTimeUtc(path), snapshot, null));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                entries.Add(new SaveEntry(id, File.GetLastWriteTimeUtc(path), null, error.Message));
            }
        }
        return entries.OrderByDescending(e => e.Modified).ToArray();
    }
}
