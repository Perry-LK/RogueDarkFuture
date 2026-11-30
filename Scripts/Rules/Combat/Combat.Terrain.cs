namespace FutureDark.Rules;

public sealed partial class Combat
{
    public int HeightBonus(Cell from, Cell to, bool ranged = true) => ranged ? 2 * Math.Max(0, Board.Level(from) - Board.Level(to)) : 0;

    public const int FallDamage = 3;

    public bool UplinkHeld => Board.Features.Any(f => f.Value == FeatureKind.Uplink &&
        (f.Key == CommanderCell || _troops.Any(t => t.Cell == f.Key)));

    /// <summary>A chain reaction may already have removed the cover a volley was aimed at; that is not an error.</summary>
    private void HitCover(Cell cell, int damage, Cell? from = null)
    {
        if (!Board.Cover.TryGetValue(cell, out int hp)) return;
        int lost = Math.Min(hp, damage);
        bool destroyed = hp <= damage;
        if (destroyed) Board.Cover.Remove(cell); else Board.Cover[cell] = hp - damage;
        _impacts.Add(new Impact(from ?? cell, cell, lost, [], Kind: destroyed ? ImpactKind.Break : ImpactKind.Chip));
        AddLog($"Cover at {cell} loses {lost} HP" + (destroyed ? " / firing lane opened." : "."));
        if (destroyed && Board.Volatile.Remove(cell, out int blast)) Explode(cell, blast);
    }

    /// <summary>A fuel cell hits everything within one cell, friend or foe, and sets off its neighbours.</summary>
    private void Explode(Cell centre, int power)
    {
        AddLog($"Fuel cell at {centre} detonates / {power} damage within one cell.");
        _impacts.Add(new Impact(centre, centre, power, [], Kind: ImpactKind.Blast));
        foreach (var enemy in _enemies.Where(e => Board.InBlast(centre, e.Cell)).ToArray())
            HitEnemy(enemy, power, centre, ["BLAST RADIUS"]);
        foreach (var troop in _troops.Where(t => Board.InBlast(centre, t.Cell)).ToArray()) HitTroop(troop, power, centre);
        if (Phase != Phase.Defeat && Board.InBlast(centre, CommanderCell)) HitCommander(power, centre);
        foreach (var relay in _tiles.Where(t => t.IsRelay && Board.InBlast(centre, t.Cell)).ToArray()) Disrupt(relay);
        foreach (var cover in Board.Cover.Keys.Where(c => Board.InBlast(centre, c)).ToArray()) HitCover(cover, power, centre);
    }

    /// <summary>Levels fallen when shoved from one cell to the next: 0 on level ground or a ramp, -1 when a ledge blocks the way up.</summary>
    private int Drop(Cell from, Cell to) => Board.CanTraverse(from, to) ? 0 :
        Board.Level(from) > Board.Level(to) ? Board.Level(from) - Board.Level(to) : -1;

    private void Collect(Cell cell, bool friendly)
    {
        if (!Board.Features.TryGetValue(cell, out var kind) || kind != FeatureKind.Cache) return;
        Board.Features.Remove(cell);
        if (!friendly) { AddLog($"Hostiles seized the supply cache at {cell}."); return; }
        Ap++;
        DrawCards(1);
        _impacts.Add(new Impact(cell, cell, 0, [], Kind: ImpactKind.Pickup));
        AddLog($"Supply cache secured at {cell} / +1 AP, draw 1.");
    }

    private void TickEnvironment()
    {
        if (Board.Hazards.TryGetValue(CommanderCell, out int hazard)) HitCommander(hazard, CommanderCell);
        if (Phase == Phase.Defeat) return;
        foreach (var enemy in _enemies.ToArray())
            if (Board.Hazards.TryGetValue(enemy.Cell, out int power)) HitEnemy(enemy, power, enemy.Cell, direct: false);
        foreach (var troop in _troops.ToArray())
            if (Board.Hazards.TryGetValue(troop.Cell, out int power)) HitTroop(troop, power, troop.Cell);
    }

    private void Disrupt(TileEffect relay)
    {
        _tiles.Remove(relay);
        AddLog($"{relay.Kind} disrupted at {relay.Cell}. Team bonus offline.");
    }
}
