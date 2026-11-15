namespace FutureDark.Rules;

public enum SiteKind { Skirmish, RedZone, Contact, Exchange, Sabotage, Headquarters }

/// <summary>One operation on a district board. Slot marks the two story-carrying contacts (1 and 2).</summary>
public sealed record Site(string Id, string Name, string Brief, SiteKind Kind, int Column, int Row, int Slot = 0)
{
    public bool IsFight => Kind is SiteKind.Skirmish or SiteKind.RedZone or SiteKind.Sabotage or SiteKind.Headquarters;
    public bool IsBoss => Kind == SiteKind.Headquarters;

    /// <summary>How completing this operation moves the district's alert level.</summary>
    public int AlertChange => Kind switch
    {
        SiteKind.RedZone => 2,
        SiteKind.Sabotage => -2,
        SiteKind.Headquarters => 0,
        _ => 1
    };
}

/// <summary>
/// A district's operations board: sites on a 5x3 block grid. Column 0 is the foothold and the last column holds
/// the headquarters. A site opens once an orthogonally adjacent site is secured, so the player expands territory
/// in any direction instead of following a fixed path.
/// </summary>
public sealed class District
{
    public const int Columns = 5, Rows = 3, BaseAlertCap = 8;

    public int Act { get; }
    public IReadOnlyList<Site> Sites { get; }
    public Site Headquarters => Sites[^1];

    private District(int act, IReadOnlyList<Site> sites) { Act = act; Sites = sites; }

    public Site? Find(string? id) => Sites.FirstOrDefault(site => site.Id == id);

    public bool Adjacent(Site a, Site b)
    {
        if (a.IsBoss || b.IsBoss) return (a.IsBoss ? b : a).Column == Headquarters.Column - 1 && a != b;
        return a.Column == b.Column ? Math.Abs(a.Row - b.Row) == 1 : a.Row == b.Row && Math.Abs(a.Column - b.Column) == 1;
    }

    public static District Generate(int seed, int act)
    {
        if (act is < 1 or > RunState.FinaleAct) throw new ArgumentOutOfRangeException(nameof(act));
        if (act == RunState.FinaleAct)
            return new District(act, [new Site("finale", "The Architect", "The last transmission", SiteKind.Headquarters, 0, 1)]);

        var random = new Random(unchecked(seed * 31 + act * 1009));
        var slots = new List<(int Column, int Row)>();
        for (int column = 0; column < Columns - 1; column++)
        {
            // The middle row always exists, so every block connects back to the foothold.
            bool top = random.Next(3) != 0, bottom = random.Next(3) != 0;
            if (!top && !bottom) { if (random.Next(2) == 0) top = true; else bottom = true; }
            if (top) slots.Add((column, 0));
            slots.Add((column, 1));
            if (bottom) slots.Add((column, 2));
        }

        var kinds = slots.Where(s => s.Column == 0).ToDictionary(s => s, _ => SiteKind.Skirmish);
        var story = new Dictionary<(int, int), int>();
        var open = slots.Where(s => s.Column > 0).OrderBy(_ => random.Next()).ToList();
        void Assign(SiteKind kind, Func<(int Column, int Row), bool> where, int slot = 0)
        {
            var pick = open.First(where);
            open.Remove(pick);
            kinds[pick] = kind;
            if (slot > 0) story[pick] = slot;
        }
        Assign(SiteKind.Exchange, s => s.Column <= 2);
        Assign(SiteKind.Contact, s => s.Column <= 2, 1);
        Assign(SiteKind.RedZone, s => s.Column >= 2);
        Assign(SiteKind.Contact, s => s.Column >= 2, 2);
        Assign(SiteKind.Sabotage, _ => true);
        foreach (var slot in open)
        {
            int roll = random.Next(100);
            kinds[slot] = roll < 18 ? SiteKind.Contact : roll < 38 && slot.Column >= 2 ? SiteKind.RedZone : SiteKind.Skirmish;
        }

        var names = new Queue<string>((act switch
        {
            1 => new[] { "Abandoned tram", "Flooded arcade", "Service alley", "Rust market", "Checkpoint 09", "Stairwell C", "Dry canal", "Shuttered clinic" },
            2 => ["Cooling yard", "Slag channel", "Assembly line", "Freight gantry", "Furnace approach", "Coke store", "Rail spur", "Press hall"],
            3 => ["Relay station", "Signal trench", "Transit junction", "Camera nest", "Dead broadcast", "Switch room", "Antenna row", "Listening post"],
            4 => ["Archive steps", "Tribunal square", "Records annex", "Ministry bridge", "Civic checkpoint", "Registry hall", "Clerks' court", "Seal office"],
            _ => ["Skybridge", "Executive plaza", "Glass concourse", "Tower lobby", "Security exchange", "Atrium nine", "Mirror walk", "Penthouse lift"]
        }).OrderBy(_ => random.Next()));
        string Place() { string name = names.Dequeue(); names.Enqueue(name); return name; }

        var sites = slots.Select(slot =>
        {
            var kind = kinds[slot];
            string name = kind switch
            {
                SiteKind.Exchange => "The Night Exchange",
                SiteKind.Contact => act == 1 ? "A light in the ruins" : "A crack in the glass",
                SiteKind.RedZone => "Red zone / " + Place(),
                SiteKind.Sabotage => "Blind spot / " + Place(),
                _ => Place()
            };
            string brief = kind switch
            {
                SiteKind.RedZone => "Coordinated squad. Veteran card, supply and extra funds. Alert +2.",
                SiteKind.Exchange => "Buy cards and supplies. Refit or remove cards. Alert +1.",
                SiteKind.Contact => "A choice with lasting consequences. Alert +1.",
                SiteKind.Sabotage => "Cut the district's eyes. Small payout, no card. Alert -2.",
                _ => slot.Column == 0 ? "Patrol detail. Card and funds. Alert +1." : "Tactical squad. Card and funds. Alert +1."
            };
            return new Site($"d{act}-{slot.Column}-{slot.Row}", name, brief, kind, slot.Column, slot.Row, story.GetValueOrDefault(slot));
        }).ToList();
        string boss = new[] { "The Warden", "The Furnace Marshal", "The Listener", "The Prefect", "The Glass Marshal" }[act - 1];
        sites.Add(new Site($"d{act}-hq", boss, "District command. Doctrine and veteran card.", SiteKind.Headquarters, Columns - 1, 1));
        return new District(act, sites);
    }
}
