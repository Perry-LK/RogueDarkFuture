namespace FutureDark.Rules;

public enum RunScreen { City, District, Combat, Reward, Event, Vendor, Doctrine, Complete, Defeat }
public sealed record ShopOffer(string Kind, string DefinitionId, int Price);
public sealed record RewardOffer(CardDef Card, bool Upgraded);

/// <summary>
/// A whole campaign: faction, deck, doctrines, the current district's operations board and the active encounter.
/// Every mutation goes through a command that returns a <see cref="CommandResult"/>.
/// </summary>
public sealed class RunState
{
    public const int BaseMaxHp = 64, BaseFunds = 65, MainActCount = 5, FinaleAct = MainActCount + 1, MinDeck = 8;
    /// <summary>Alert levels at which the garrison becomes watchful and then hunts you. Lockdown is <see cref="AlertCap"/>.</summary>
    public const int WatchfulAlert = 2, HuntedAlert = 5;
    /// <summary>The standing reward for liberating all five districts instead of the required four.</summary>
    public static readonly StatMod[] UnitedCity = [new(Stat.MaxHp, 8), new(Stat.FirstRoundAp, 1)];
    public const string UnitedCityText = "City united: +8 maximum HP, +1 AP in the first round of every fight, and a second doctrine.";

    /// <summary>Every run-long modifier a run has: leader passive, adopted doctrines and the united-city bonus.</summary>
    public static StatSheet StatsFor(FactionId faction, IEnumerable<string> doctrines, int districts) => new(
        Content.Faction(faction).Leader.Passive.Concat(doctrines.SelectMany(id => Content.Doctrine(id).Mods))
            .Concat(districts >= MainActCount ? UnitedCity : []));

    public static int CardPrice(CardDef card) => card.Cost == 0 ? 50 : card.Kind == CardKind.Troop ? 65 : 55;
    public static int VictoryFunds(SiteKind kind) => kind switch { SiteKind.Headquarters => 44, SiteKind.RedZone => 28, SiteKind.Sabotage => 8, _ => 14 };

    public static string ActTitle(int act) => act switch
    {
        1 => "The Outer Blocks", 2 => "The Foundry Belt", 3 => "The Signal Ward",
        4 => "The Civic Spire", 5 => "The Glass Ward", 6 => "Central Command",
        _ => throw new ArgumentOutOfRangeException(nameof(act))
    };

    private readonly HashSet<string> _storyFlags = [];
    private readonly List<Card> _deck;
    private readonly HashSet<string> _completed = [];
    private readonly HashSet<int> _completedActs = [];
    private readonly List<string> _doctrines = [];
    private readonly List<string> _supplies;
    private readonly HashSet<int> _purchased = [];
    private int _hp, _nextId, _removals, _refits, _doctrinePicks;
    private string? _current;
    private RunSnapshot? _roomEntry;

    public FactionDef Faction { get; }
    public LeaderDef Leader => Faction.Leader;
    public int UnlockTier { get; }
    public string RunId { get; private set; } = Guid.NewGuid().ToString("N");
    public int Seed { get; }
    public int Act { get; private set; } = 1;
    public string ActName => ActTitle(Act);
    /// <summary>What kind of place the current district is in this run.</summary>
    public ZoneDef Zone => Zones.For(Seed, Act);
    public StatSheet Stats { get; private set; }
    public District District { get; private set; }
    public int Alert { get; private set; }
    public RunScreen Screen { get; private set; } = RunScreen.City;
    public Combat? Battle { get; private set; }
    public int Funds { get; private set; }
    public int TotalCombos { get; private set; }
    public int TotalEnemyCombos { get; private set; }
    public int Victories { get; private set; }
    public string RewardNote { get; private set; } = "";
    public IReadOnlyList<RewardOffer> Rewards { get; private set; } = [];
    public IReadOnlyList<ShopOffer> Shop { get; private set; } = [];
    public IReadOnlyList<DoctrineDef> DoctrineOffers { get; private set; } = [];

    public int MaxHp => Math.Max(1, BaseMaxHp + Stats[Stat.MaxHp]);
    public int Hp => Screen == RunScreen.Combat && Battle is not null ? Battle.OrganisationHp : _hp;
    public int SupplySlots => Math.Max(1, Combat.BaseSupplySlots + Stats[Stat.SupplySlots]);
    public int AlertCap => Math.Max(3, District.BaseAlertCap + Stats[Stat.AlertCap]);
    public bool Lockdown => Act != FinaleAct && Alert >= AlertCap;
    /// <summary>0 quiet, 1 watchful (+2 enemy HP), 2 hunted (+4 HP and an extra patrol), 3 lockdown (only the HQ remains).</summary>
    public int AlertTier => Lockdown ? 3 : Alert >= HuntedAlert ? 2 : Alert >= WatchfulAlert ? 1 : 0;
    public int RemovalPrice => 60 + _removals * 20;
    public int RefitPrice => 70 + _refits * 25;
    /// <summary>Doctrines still to choose at the current milestone (2 after the fifth district, otherwise 1).</summary>
    public int DoctrinePicks => Screen == RunScreen.Doctrine ? _doctrinePicks : 0;
    public bool CentreUnlocked => _completedActs.Count * 3 >= MainActCount * 2;
    public IReadOnlySet<string> StoryFlags => _storyFlags;
    public IReadOnlyList<Card> Deck => _deck;
    public IReadOnlySet<string> Completed => _completed;
    public IReadOnlySet<int> CompletedActs => _completedActs;
    public IReadOnlyList<string> Doctrines => _doctrines;
    public IReadOnlyList<string> Supplies => Battle?.Supplies ?? _supplies;
    public IReadOnlySet<int> Purchased => _purchased;
    public Site? CurrentSite => District.Find(_current);
    public IReadOnlyList<string> Available => Screen is RunScreen.Complete or RunScreen.Defeat ? [] :
        District.Sites.Where(IsAvailable).Select(site => site.Id).ToArray();

    public RunState(int seed, FactionId faction = FactionId.Resistance, int unlockTier = 0)
    {
        if (unlockTier is < 0 or > Unlocks.MaxTier) throw new ArgumentOutOfRangeException(nameof(unlockTier));
        Faction = Content.Faction(faction);
        UnlockTier = unlockTier;
        Seed = seed;
        _deck = Content.StartingDeck(faction);
        _nextId = _deck.Count + 1;
        _supplies = Faction.StarterSupplies.ToList();
        Stats = new StatSheet(Leader.Passive);
        _hp = MaxHp;
        Funds = BaseFunds + Stats[Stat.StartFunds];
        District = District.Generate(seed, 1);
    }

    /// <summary>A site opens beside secured territory. Lockdown closes everything except the headquarters.</summary>
    public bool IsAvailable(Site site) => !_completed.Contains(site.Id) && (Lockdown ? site.IsBoss :
        site.Column == 0 || District.Sites.Any(other => _completed.Contains(other.Id) && District.Adjacent(site, other)));

    private int SiteSeed(Site site) => unchecked(Seed * 397 + Act * 7919 + site.Column * 101 + site.Row * 17);
    private void RefreshStats() => Stats = StatsFor(Faction.Id, _doctrines, _completedActs.Count);
    private void Heal(int amount) => _hp = Math.Clamp(_hp + amount, 1, MaxHp);
    private bool GainSupply(Random random)
    {
        if (_supplies.Count >= SupplySlots) return false;
        _supplies.Add(Content.Supplies[random.Next(Content.Supplies.Length)].Id);
        return true;
    }

    public CommandResult StartAct(int act)
    {
        if (Screen != RunScreen.City) return CommandResult.Reject("Return to the city overview first.");
        if (act == FinaleAct ? !CentreUnlocked : act is < 1 or > MainActCount || _completedActs.Contains(act) ||
            (act > 1 && !_completedActs.Contains(act - 1)))
            return CommandResult.Reject("This district is not available yet.");
        Act = act;
        District = District.Generate(Seed, act);
        _current = null;
        _completed.Clear();
        Alert = 0;
        Screen = RunScreen.District;
        _roomEntry = null;
        return CommandResult.Success();
    }

    public CommandResult Enter(string siteId)
    {
        var site = District.Find(siteId);
        if (Screen != RunScreen.District || site is null || !IsAvailable(site))
            return CommandResult.Reject("Choose an open operation next to secured territory.");
        _roomEntry = Capture() with { ReplaySite = siteId };
        _current = siteId;
        _purchased.Clear();
        RewardNote = "";
        if (site.Kind == SiteKind.Contact) Screen = RunScreen.Event;
        else if (site.Kind == SiteKind.Exchange) OpenVendor(site);
        else BeginFight(site);
        return CommandResult.Success();
    }

    private int Discounted(int price) => Math.Max(1, price * (100 - Math.Clamp(Stats[Stat.VendorDiscount], 0, 90)) / 100);

    private void OpenVendor(Site site)
    {
        var random = new Random(SiteSeed(site));
        var pool = Unlocks.Cards(UnlockTier, Faction.Id);
        var cards = pool.Where(c => c.Faction is not null).OrderBy(_ => random.Next()).Take(3)
            .Concat(pool.Where(c => c.Faction is null).OrderBy(_ => random.Next()).Take(3));
        Shop = cards.Select(c => new ShopOffer("card", c.Id, Discounted(CardPrice(c) - (_storyFlags.Contains("broker") ? 8 : 0))))
            .Concat(Content.Supplies.OrderBy(_ => random.Next()).Take(3).Select(s => new ShopOffer("supply", s.Id, Discounted(s.Price))))
            .ToArray();
        Screen = RunScreen.Vendor;
    }

    private void BeginFight(Site site)
    {
        var random = new Random(SiteSeed(site));
        var squad = Encounters.Squad(Zone, Act, site, random, AlertTier, _storyFlags, Faction.Id);
        var board = Board.Generate(SiteSeed(site), Zone, site.Column);
        var positions = new List<Cell>();
        Cell anchor = new(board.Width / 2, 1);
        foreach (var _ in squad)
        {
            var options = board.Cells.Where(board.Accessible).Where(c => c.Y < board.Height - 2 &&
                !positions.Contains(c) && !board.Hazards.ContainsKey(c) && !board.Features.ContainsKey(c)).ToArray();
            positions.Add(positions.Count == 0 ? anchor : options.OrderBy(c => c.Distance(anchor) + random.NextDouble() * 2).First());
        }
        Battle = new Combat(_deck, _hp, board, squad.Select((definition, i) => new Spawn(definition, positions[i])),
            SiteSeed(site), new Loadout(Stats, _supplies, Leader.Ability));
        Screen = RunScreen.Combat;
    }

    public CommandResult FinishBattle()
    {
        if (Screen != RunScreen.Combat || Battle is null || Battle.Phase is not (Phase.Victory or Phase.Defeat))
            return CommandResult.Reject("There is no completed encounter to claim.");
        _hp = Battle.OrganisationHp;
        TotalCombos += Battle.ComboHits;
        TotalEnemyCombos += Battle.EnemyComboHits;
        _supplies.Clear();
        _supplies.AddRange(Battle.Supplies);
        if (Battle.Phase == Phase.Defeat)
        {
            Screen = RunScreen.Defeat;
            Battle = null;
            _roomEntry = null;
            return CommandResult.Success();
        }
        Victories++;
        var site = CurrentSite!;
        bool veteran = site.IsBoss || site.Kind == SiteKind.RedZone;
        int funds = Math.Max(0, VictoryFunds(site.Kind) + Stats[Stat.VictoryFunds]) + Battle.Bounty;
        int healed = Math.Max(0, (site.IsBoss ? 18 : 3) + Stats[Stat.VictoryHeal]);
        Funds += funds;
        Heal(healed);
        RewardNote = $"+{funds} funds. Recovered {healed} HP (up to maximum).";
        if (site.Kind == SiteKind.Sabotage) RewardNote += "\nSurveillance cut: district alert falls by 2.";
        var random = new Random(SiteSeed(site) ^ 0x4a19);
        if ((site.Kind == SiteKind.RedZone || random.Next(3) == 0) && GainSupply(random))
            RewardNote += $"\nSupply acquired: {Content.Supply(_supplies[^1]).Name}.";
        Rewards = site.Kind == SiteKind.Sabotage ? [] : RollRewards(random, veteran);
        if (veteran && Rewards.Count > 0) RewardNote += "\nVeteran requisition: these cards arrive already upgraded.";
        Screen = RunScreen.Reward;
        Battle = null;
        return CommandResult.Success();
    }

    private RewardOffer[] RollRewards(Random random, bool upgraded)
    {
        int count = Math.Max(1, 3 + Stats[Stat.RewardChoices]);
        var pool = Unlocks.Cards(UnlockTier, Faction.Id).OrderBy(_ => random.Next()).ToArray();
        // Two thirds of each offer come from the faction's own pool so decks keep their identity.
        var own = pool.Where(c => c.Faction is not null).Take((count * 2 + 2) / 3).ToArray();
        return own.Concat(pool.Where(c => c.Faction is null)).Take(count).Select(c => new RewardOffer(c, upgraded)).ToArray();
    }

    public CommandResult ClaimReward(int? index)
    {
        if (Screen != RunScreen.Reward) return CommandResult.Reject("No reward is pending.");
        if (index is { } chosen)
        {
            if (chosen < 0 || chosen >= Rewards.Count) return CommandResult.Reject("Choose one of the offered cards.");
            _deck.Add(new Card(_nextId++, Rewards[chosen].Card, Rewards[chosen].Upgraded));
        }
        Rewards = [];
        CompleteSite();
        return CommandResult.Success();
    }

    public CommandResult Purchase(int index)
    {
        if (Screen != RunScreen.Vendor || index < 0 || index >= Shop.Count || _purchased.Contains(index))
            return CommandResult.Reject("That offer is not available.");
        var offer = Shop[index];
        if (Funds < offer.Price) return CommandResult.Reject("Insufficient funds.");
        if (offer.Kind == "supply")
        {
            if (_supplies.Count >= SupplySlots) return CommandResult.Reject("Supply belt full. Sell a supply first.");
            _supplies.Add(offer.DefinitionId);
        }
        else _deck.Add(new Card(_nextId++, Content.Card(offer.DefinitionId)));
        Funds -= offer.Price;
        _purchased.Add(index);
        return CommandResult.Success("Purchased. Your run inventory has been updated.");
    }

    public CommandResult SellSupply(int slot)
    {
        if (Screen != RunScreen.Vendor || slot < 0 || slot >= _supplies.Count)
            return CommandResult.Reject("Select an owned supply at the vendor.");
        int amount = Content.Supply(_supplies[slot]).Price / 2;
        _supplies.RemoveAt(slot);
        Funds += amount;
        return CommandResult.Success($"Supply sold for {amount} funds.");
    }

    public CommandResult RemoveCard(int cardId)
    {
        if (Screen != RunScreen.Vendor) return CommandResult.Reject("Card removal requires a vendor.");
        if (_deck.Count <= MinDeck) return CommandResult.Reject("Keep at least eight cards in your deck.");
        if (Funds < RemovalPrice) return CommandResult.Reject("Insufficient funds for card removal.");
        var card = _deck.SingleOrDefault(c => c.Id == cardId);
        if (card is null) return CommandResult.Reject("That card is not in this run's deck.");
        Funds -= RemovalPrice;
        _removals++;
        _deck.Remove(card);
        return CommandResult.Success("Card removed permanently from this run.");
    }

    public CommandResult RefitCard(int cardId)
    {
        if (Screen != RunScreen.Vendor) return CommandResult.Reject("Refits require a vendor.");
        if (Funds < RefitPrice) return CommandResult.Reject("Insufficient funds for a refit.");
        if (!Upgrade(cardId)) return CommandResult.Reject("Choose a card that has not been upgraded.");
        Funds -= RefitPrice;
        _refits++;
        return CommandResult.Success("Card upgraded permanently for this run.");
    }

    private bool Upgrade(int? cardId)
    {
        int index = _deck.FindIndex(c => c.Id == cardId && !c.Upgraded);
        if (index < 0) return false;
        _deck[index] = _deck[index] with { Upgraded = true };
        return true;
    }

    public CommandResult LeaveVendor()
    {
        if (Screen != RunScreen.Vendor) return CommandResult.Reject("You are not at a vendor.");
        CompleteSite();
        return CommandResult.Success();
    }

    public string EventId
    {
        get
        {
            if (CurrentSite is not { Kind: SiteKind.Contact } site) return "";
            if (site.Slot == 1 && Act <= 3) return new[] { "courier", "relay", "aftermath" }[Act - 1];
            if (site.Slot == 2 && Act == 1) return "broker";
            if (site.Slot == 2 && Act >= 3 && _storyFlags.Contains("broker") && !_storyFlags.Contains("dividend")) return "dividend";
            return Events.Pool[(SiteSeed(site) & int.MaxValue) % Events.Pool.Length];
        }
    }
    public string EventStory => Events.All.TryGetValue(EventId, out var e) ? e.Story(this) : "";
    public IReadOnlyList<EventChoice> EventChoices => Events.All.TryGetValue(EventId, out var e) ? e.Choices(this) : [];

    public CommandResult ResolveEvent(string choiceId, int? cardId = null)
    {
        if (Screen != RunScreen.Event) return CommandResult.Reject("This event has already resolved.");
        var choice = EventChoices.SingleOrDefault(c => c.Id == choiceId);
        if (choice is null) return CommandResult.Reject("Choose an offered event option.");
        if (Funds < choice.Cost) return CommandResult.Reject("Insufficient funds for that option.");
        var outcome = choice.Result;
        if (outcome.NeedsSlot && _supplies.Count >= SupplySlots) return CommandResult.Reject("Supply belt full. Choose another option.");
        if (outcome.Upgrade && !Upgrade(cardId)) return CommandResult.Reject("Choose a card that has not been upgraded.");
        if (outcome.Remove)
        {
            var card = _deck.SingleOrDefault(c => c.Id == cardId);
            if (card is null || _deck.Count <= MinDeck) return CommandResult.Reject("Choose an owned card and keep at least eight.");
            _deck.Remove(card);
        }
        Funds += outcome.Funds - choice.Cost;
        if (outcome.Heal > 0) Heal(outcome.Heal);
        if (outcome.Flag is not null) _storyFlags.Add(outcome.Flag);
        if (outcome.Supply) GainSupply(new Random(SiteSeed(CurrentSite!) ^ 0x1673));
        Alert = Math.Clamp(Alert + outcome.Alert, 0, AlertCap);
        if (outcome.Fight) { BeginFight(CurrentSite!); return CommandResult.Success(); }
        CompleteSite();
        return CommandResult.Success("Event resolved.");
    }

    private void CompleteSite()
    {
        var site = CurrentSite ?? throw new InvalidOperationException("No active operation.");
        _completed.Add(site.Id);
        _roomEntry = null;
        Alert = Math.Clamp(Alert + site.AlertChange, 0, AlertCap);
        if (!site.IsBoss) { Screen = RunScreen.District; return; }
        if (Act == FinaleAct) { Screen = RunScreen.Complete; return; }
        _completedActs.Add(Act);
        int before = MaxHp;
        RefreshStats();
        if (MaxHp > before) Heal(MaxHp - before);
        _doctrinePicks = _completedActs.Count >= MainActCount ? 2 : 1;
        RollDoctrines();
    }

    private void RollDoctrines()
    {
        var random = new Random(unchecked(Seed * 613 + Act * 97));
        var pool = Unlocks.Doctrines(UnlockTier, Faction.Id).Where(d => !_doctrines.Contains(d.Id)).OrderBy(_ => random.Next()).ToArray();
        // Lead with a faction doctrine when one remains so every milestone can deepen the leader's identity.
        DoctrineOffers = pool.Where(d => d.Faction is not null).Take(1).Concat(pool.Where(d => d.Faction is null))
            .Concat(pool.Where(d => d.Faction is not null).Skip(1)).Take(3).ToArray();
        Screen = DoctrineOffers.Count > 0 ? RunScreen.Doctrine : RunScreen.City;
    }

    /// <summary>Adopt one of the offered doctrines, or pass null to decline whatever remains at this milestone.</summary>
    public CommandResult ChooseDoctrine(string? id)
    {
        if (Screen != RunScreen.Doctrine) return CommandResult.Reject("No doctrine decision is pending.");
        if (id is not null)
        {
            if (DoctrineOffers.All(d => d.Id != id)) return CommandResult.Reject("Choose one of the offered doctrines.");
            _doctrines.Add(id);
            RefreshStats();
            _hp = Math.Min(_hp, MaxHp);
            while (_supplies.Count > SupplySlots) _supplies.RemoveAt(_supplies.Count - 1);
            if (--_doctrinePicks > 0)
            {
                RollDoctrines();
                if (Screen == RunScreen.Doctrine) return CommandResult.Success();
            }
        }
        _doctrinePicks = 0;
        DoctrineOffers = [];
        Screen = RunScreen.City;
        return CommandResult.Success();
    }

    public RunSnapshot SnapshotForSave()
    {
        if (Screen is RunScreen.Defeat or RunScreen.Complete || Battle?.Phase == Phase.Defeat)
            throw new InvalidOperationException("A finished run cannot be saved.");
        return _roomEntry ?? Capture();
    }

    private RunSnapshot Capture() => new()
    {
        RunId = RunId, Faction = Faction.Id, Seed = Seed, Act = Act, Hp = _hp, Funds = Funds, Screen = Screen, UnlockTier = UnlockTier,
        StoryFlags = _storyFlags.ToArray(), Cards = _deck.Select(c => new SavedCard(c.Id, c.Definition.Id, c.Upgraded)).ToArray(),
        Doctrines = _doctrines.ToArray(), Supplies = _supplies.ToArray(), Completed = _completed.ToArray(),
        CompletedActs = _completedActs.ToArray(), Alert = Alert, Current = _current,
        TotalCombos = TotalCombos, TotalEnemyCombos = TotalEnemyCombos, Victories = Victories, Removals = _removals, Refits = _refits,
        DoctrinePicks = DoctrinePicks
    };

    public static RunState Restore(RunSnapshot snapshot)
    {
        snapshot.Validate();
        var run = new RunState(snapshot.Seed, snapshot.Faction, snapshot.UnlockTier)
        {
            RunId = snapshot.RunId, Act = snapshot.Act, Funds = snapshot.Funds, Screen = snapshot.Screen, Alert = snapshot.Alert,
            TotalCombos = snapshot.TotalCombos, TotalEnemyCombos = snapshot.TotalEnemyCombos, Victories = snapshot.Victories,
            _removals = snapshot.Removals, _refits = snapshot.Refits, _current = snapshot.Current,
            District = District.Generate(snapshot.Seed, snapshot.Act)
        };
        run._deck.Clear();
        run._deck.AddRange(snapshot.Cards.Select(c => new Card(c.Id, Content.Card(c.DefinitionId), c.Upgraded)));
        run._nextId = run._deck.Max(c => c.Id) + 1;
        run._doctrines.AddRange(snapshot.Doctrines);
        run._completed.UnionWith(snapshot.Completed);
        run._completedActs.UnionWith(snapshot.CompletedActs);
        run.RefreshStats();
        run._hp = snapshot.Hp;
        run._supplies.Clear();
        run._supplies.AddRange(snapshot.Supplies);
        run._storyFlags.UnionWith(snapshot.StoryFlags);
        if (snapshot.Screen == RunScreen.Doctrine)
        {
            run._doctrinePicks = Math.Max(1, snapshot.DoctrinePicks);
            run.RollDoctrines();
        }
        if (snapshot.ReplaySite is not null)
        {
            var result = run.Enter(snapshot.ReplaySite);
            if (!result.Ok) throw new InvalidDataException(result.Message);
        }
        return run;
    }
}
