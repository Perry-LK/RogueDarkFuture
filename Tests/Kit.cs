using FutureDark.Rules;

/// <summary>Shared assertions and fixtures for the rule checks. Kept dependency-free on purpose.</summary>
internal static class Kit
{
    public static void Check(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); }

    public static void Equal<T>(T expected, T actual, string message = "") where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{message} Expected {expected}; got {actual}.");
    }

    public static void Ok(CommandResult result) => Check(result.Ok, result.Message);

    public static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }

    public static Card[] Deck(params string[] ids) => ids.Select((id, index) => new Card(index + 1, Content.Card(id))).ToArray();
    public static Card[] Copies(string id, int count) => Deck(Enumerable.Repeat(id, count).ToArray());

    public static EnemyDef Rest(int hp = 100) => new("test", "Test", hp, [new(EnemyActionKind.Rest, 0, AttackPattern.Cross, "Wait")]);
    public static EnemyDef Attacker(int power, int hp = 100, AttackPattern pattern = AttackPattern.Cross, EnemyMove movement = EnemyMove.Hold)
        => new("attacker", "Attacker", hp, [new(EnemyActionKind.Attack, power, pattern, "Fire")], Movement: movement);

    public static StatSheet Sheet(params StatMod[] mods) => new(mods);
    public static StatSheet Passive(FactionId faction) => new(Content.Faction(faction).Leader.Passive);
    public static StatSheet Doctrine(params string[] ids) => new(ids.SelectMany(id => Content.Doctrine(id).Mods));
    public static AbilityDef Ability(FactionId faction) => Content.Faction(faction).Leader.Ability;

    public static Combat Fight(Card[] cards, IEnumerable<Spawn>? spawns = null, string[]? supplies = null, StatSheet? stats = null,
        AbilityDef? ability = null, int hp = 56, Board? board = null)
        => new(cards, hp, board ?? new Board(), spawns ?? [new Spawn(Rest(), new Cell(2, 1))], 42,
            new Loadout(stats ?? StatSheet.Empty, supplies ?? [], ability));

    public static int InHand(Combat battle, string id) => battle.Hand.First(key => battle.GetCard(key).Definition.Id == id);
    public static void Play(Combat battle, string id, Cell? target = null)
    {
        if (Content.Card(id).Piece is null) { Ok(battle.Play(InHand(battle, id), target)); return; }
        var recruit = battle.Reserve.First(c => c.Definition.Id == id);
        int order = battle.Hand.Where(i => battle.GetCard(i).Definition.Effect == EffectKind.Deploy)
            .OrderByDescending(i => i == recruit.Id).First();
        Ok(battle.Play(order, target, recruit.Id));
    }

    public static void FireTeam(Combat battle)
    {
        foreach (var t in battle.Troops.Where(t => t.CanAttack))
        {
            if (battle.Phase != Phase.Command) break;
            var cells = battle.AttackCells(t.Kind, t.Cell);
            if (battle.Enemies.Any(e => cells.Contains(e.Cell)) || battle.Board.Cover.Keys.Any(cells.Contains))
                Ok(battle.Attack(t.Card.Id));
        }
    }

    public static void End(Combat battle)
    {
        if (battle.Phase == Phase.Command) FireTeam(battle);
        if (battle.Phase == Phase.Command) Ok(battle.EndTurn());
        if (battle.Phase == Phase.Discard) Ok(battle.ConfirmDiscard(battle.Hand.Take(battle.RequiredDiscards).ToArray()));
        battle.AssertConservation();
    }

    /// <summary>A throwaway folder under the test output directory; callers delete it in a finally block.</summary>
    public static string Scratch(string name)
        => Path.Combine(AppContext.BaseDirectory, "scratch", name + "-" + Guid.NewGuid().ToString("N"));

    /// <summary>Best effort: a scanner or sync client may still hold a scratch file, and that must not fail a check.</summary>
    public static void Cleanup(string folder)
    {
        for (int attempt = 0; attempt < 5 && Directory.Exists(folder); attempt++)
        {
            try { Directory.Delete(folder, true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Thread.Sleep(20 << attempt); }
        }
    }

    /// <summary>A legal chain of secured operations that opens <paramref name="target"/>, starting at the foothold.</summary>
    public static string[] PathTo(District district, Site target)
    {
        var parent = new Dictionary<string, Site?>();
        var queue = new Queue<Site>();
        foreach (var site in district.Sites.Where(s => s.Column == 0)) { parent[site.Id] = null; queue.Enqueue(site); }
        while (queue.TryDequeue(out var site))
        {
            if (site.IsBoss) continue;
            foreach (var next in district.Sites.Where(n => !parent.ContainsKey(n.Id) && district.Adjacent(site, n)))
            { parent[next.Id] = site; queue.Enqueue(next); }
        }
        Check(parent.ContainsKey(target.Id), $"Site {target.Id} cannot be reached from the foothold.");
        var path = new List<string>();
        for (var step = parent[target.Id]; step is not null; step = parent[step.Id]) path.Add(step.Id);
        path.Reverse();
        return path.ToArray();
    }

    /// <summary>
    /// Restores a run standing inside the first site matching <paramref name="pick"/> of the given district,
    /// with a legal chain of secured operations behind it. <paramref name="adjust"/> edits the checkpoint first.
    /// </summary>
    public static RunState AtSite(RunSnapshot origin, int act, Func<Site, bool> pick, Func<RunSnapshot, RunSnapshot>? adjust = null)
    {
        var district = District.Generate(origin.Seed, act);
        var site = district.Sites.First(pick);
        var snapshot = origin with
        {
            Act = act, Screen = RunScreen.District, Completed = PathTo(district, site), Current = null, ReplaySite = site.Id,
            Alert = 0, CompletedActs = Enumerable.Range(1, act - 1).Where(a => a <= RunState.MainActCount).ToArray()
        };
        return RunState.Restore(adjust is null ? snapshot : adjust(snapshot));
    }

    public static RunState AtSite(int seed, SiteKind kind, int act = 1, FactionId faction = FactionId.Resistance, int funds = 350, int alert = 0)
        => AtSite(new RunState(seed, faction).SnapshotForSave(), act, site => site.Kind == kind, s => s with { Funds = funds, Alert = alert });

    /// <summary>
    /// Wins the run's current encounter after cutting every enemy to 1 HP. For checks that need the
    /// consequence of a victory rather than the fight itself. Returns the finished encounter.
    /// </summary>
    public static Combat QuickWin(RunState run)
    {
        var battle = run.Battle ?? throw new InvalidOperationException("No encounter is active.");
        foreach (var enemy in battle.Enemies) { enemy.Hp = 1; enemy.Block = 0; }
        AutoPlayer.WinBattle(battle);
        Check(battle.Phase == Phase.Victory, "A squad at 1 HP must be beatable by the tactical policy.");
        Ok(run.FinishBattle());
        return battle;
    }
}
