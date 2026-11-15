namespace FutureDark.Rules;

/// <summary>
/// Every run-long modifier in the game. Leader passives and doctrines are lists of <see cref="StatMod"/>;
/// rules read the summed <see cref="StatSheet"/> instead of checking for specific content ids.
/// To add a modifier: add a member here, read it where the rule applies, then reference it from content.
/// </summary>
public enum Stat
{
    MaxHp, StartFunds, VictoryFunds, VictoryHeal, VendorDiscount, RewardChoices, AlertCap,
    ApPerRound, FirstRoundAp, DrawPerRound, FirstRoundDraw, StartBlock, RoundBlock,
    TroopAttack, TroopHp, FormationAttack, FormationBlock, LoneAttack, MovedAttack, HeldAttack,
    IntelRange, OpeningIntel, GhostSignal, MarkDamage, Corrosion, TrapDamage, CardDamage, JamDuration,
    SupplyUses, SupplySlots, AbilityHaste
}

public readonly record struct StatMod(Stat Stat, int Amount);

public sealed class StatSheet
{
    public static readonly StatSheet Empty = new([]);
    private readonly int[] _values = new int[Enum.GetValues<Stat>().Length];

    public StatSheet(IEnumerable<StatMod> mods)
    {
        foreach (var mod in mods) _values[(int)mod.Stat] += mod.Amount;
    }

    public int this[Stat stat] => _values[(int)stat];
}
