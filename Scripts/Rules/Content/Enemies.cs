namespace FutureDark.Rules;

public static partial class Content
{
    private static EnemyStep Step(EnemyActionKind kind, int power, AttackPattern pattern, string name) => new(kind, power, pattern, name);

    public static readonly EnemyDef Patrol = new("patrol", "Patrol", 14,
    [
        Step(EnemyActionKind.Attack, 4, AttackPattern.Cross, "Suppression"),
        Step(EnemyActionKind.Reinforce, 3, AttackPattern.Cross, "Shield protocol"),
        Step(EnemyActionKind.Attack, 4, AttackPattern.Cross, "Suppression"),
        Step(EnemyActionKind.Rest, 0, AttackPattern.Cross, "Reload")
    ], Movement: EnemyMove.Step);
    public static readonly EnemyDef Enforcer = new("enforcer", "Enforcer", 17,
    [
        Step(EnemyActionKind.Reinforce, 4, AttackPattern.Adjacent, "Brace"),
        Step(EnemyActionKind.Attack, 6, AttackPattern.Adjacent, "Breach order"),
        Step(EnemyActionKind.Rest, 0, AttackPattern.Adjacent, "Vent")
    ], EnemyRole.Shield, EnemyMove.Step);
    public static readonly EnemyDef Controller = new("controller", "Controller", 13,
    [
        Step(EnemyActionKind.Hazard, 3, AttackPattern.Column, "Live grid"),
        Step(EnemyActionKind.Attack, 4, AttackPattern.Column, "Signal purge"),
        Step(EnemyActionKind.Reinforce, 3, AttackPattern.Column, "Recalibrate")
    ], EnemyRole.Controller, EnemyMove.Diagonal);
    public static readonly EnemyDef Spotter = new("spotter", "Signal Spotter", 13,
    [
        Step(EnemyActionKind.Mark, 1, AttackPattern.Cross, "Paint target"),
        Step(EnemyActionKind.Attack, 3, AttackPattern.Cross, "Tagged burst"),
        Step(EnemyActionKind.Rest, 0, AttackPattern.Cross, "Retune")
    ], EnemyRole.Spotter, EnemyMove.Step);
    public static readonly EnemyDef Sniper = new("sniper", "Rail Sniper", 17,
    [
        Step(EnemyActionKind.Rest, 0, AttackPattern.Column, "Acquire"),
        Step(EnemyActionKind.Attack, 5, AttackPattern.Column, "Precision shot"),
        Step(EnemyActionKind.Reinforce, 3, AttackPattern.Column, "Reload")
    ], EnemyRole.Sniper, EnemyMove.Step);
    public static readonly EnemyDef Commander = new("commander", "Command Officer", 24,
    [
        Step(EnemyActionKind.Command, 2, AttackPattern.Adjacent, "Synchronise"),
        Step(EnemyActionKind.Attack, 4, AttackPattern.Cross, "Execute order"),
        Step(EnemyActionKind.Reinforce, 4, AttackPattern.Adjacent, "Regroup")
    ], EnemyRole.Commander, EnemyMove.Step);
    public static readonly EnemyDef Reinforcer = new("reinforcer", "Relay Carrier", 22,
    [
        Step(EnemyActionKind.Reinforce, 4, AttackPattern.Cross, "Open channel"),
        Step(EnemyActionKind.Rest, 0, AttackPattern.Cross, "Transmit"),
        Step(EnemyActionKind.Summon, 1, AttackPattern.Cross, "Deploy drone"),
        Step(EnemyActionKind.Attack, 3, AttackPattern.Cross, "Covering fire")
    ], EnemyRole.Reinforcer, EnemyMove.Diagonal);
    public static readonly EnemyDef Pusher = new("pusher", "Riot Driver", 21,
    [
        Step(EnemyActionKind.Push, 4, AttackPattern.Adjacent, "Drive back"),
        Step(EnemyActionKind.Attack, 5, AttackPattern.Adjacent, "Shock baton"),
        Step(EnemyActionKind.Rest, 0, AttackPattern.Adjacent, "Recharge")
    ], EnemyRole.Pusher, EnemyMove.Knight);
    public static readonly EnemyDef Engineer = new("engineer", "Field Engineer", 16,
    [
        Step(EnemyActionKind.Repair, 5, AttackPattern.Adjacent, "Field repairs"),
        Step(EnemyActionKind.Attack, 3, AttackPattern.Cross, "Rivet gun"),
        Step(EnemyActionKind.Reinforce, 3, AttackPattern.Adjacent, "Weld plating")
    ], EnemyRole.Support, EnemyMove.Step);
    public static readonly EnemyDef ResponseDrone = new("drone", "Response Drone", 7,
    [
        Step(EnemyActionKind.Rest, 0, AttackPattern.Adjacent, "Initialise"),
        Step(EnemyActionKind.Attack, 2, AttackPattern.Adjacent, "Pulse")
    ], Movement: EnemyMove.Step);
    public static readonly EnemyDef Warden = new("warden", "The Warden", 48,
    [
        Step(EnemyActionKind.Command, 2, AttackPattern.Row, "Command link"),
        Step(EnemyActionKind.Attack, 8, AttackPattern.Column, "Compliance order"),
        Step(EnemyActionKind.Lockdown, 0, AttackPattern.Cross, "District lockdown"),
        Step(EnemyActionKind.Attack, 9, AttackPattern.Cross, "Final notice"),
        Step(EnemyActionKind.Rest, 0, AttackPattern.Cross, "System recovery")
    ], EnemyRole.Commander, EnemyMove.Step);
    public static readonly EnemyDef Architect = new("architect", "The Architect", 65,
    [
        Step(EnemyActionKind.Command, 2, AttackPattern.Cross, "Network orders"),
        Step(EnemyActionKind.Attack, 7, AttackPattern.Column, "Erase signal"),
        Step(EnemyActionKind.Hazard, 4, AttackPattern.Cross, "Live streets"),
        Step(EnemyActionKind.Summon, 1, AttackPattern.Cross, "Reserve detail"),
        Step(EnemyActionKind.Attack, 8, AttackPattern.Cross, "Final directive"),
        Step(EnemyActionKind.Rest, 0, AttackPattern.Cross, "Rebuild")
    ], EnemyRole.Commander, EnemyMove.Step);
}

/// <summary>Chooses and scales the enemy squad for a site. Pure and deterministic for a given random source.</summary>
public static class Encounters
{
    public static EnemyDef[] Squad(int act, Site site, Random random, int alertTier, IReadOnlySet<string> flags)
    {
        bool finale = act == RunState.FinaleAct, boss = site.Kind == SiteKind.Headquarters, elite = site.Kind == SiteKind.RedZone;
        EnemyDef[] squad;
        if (finale) squad = [Content.Architect, Content.Commander, Content.Sniper, Content.Spotter];
        else if (boss) squad = act switch
        {
            1 => [Content.Warden, Content.Enforcer, Content.Spotter],
            2 => [Content.Controller with { Id = "furnace", Hp = 48 }, Content.Pusher, Content.Enforcer],
            3 => [Content.Commander with { Id = "listener", Hp = 52 }, Content.Spotter, Content.Sniper],
            4 => [Content.Reinforcer with { Id = "prefect", Hp = 54 }, Content.Commander, Content.Engineer],
            _ => [Content.Warden with { Id = "marshal", Hp = 60 }, Content.Commander, Content.Sniper]
        };
        else if (elite)
        {
            EnemyDef[][] elites = act == 1 ? [[Content.Commander, Content.Enforcer, Content.Patrol]] :
                [[Content.Controller, Content.Pusher, Content.Reinforcer], [Content.Commander, Content.Sniper, Content.Engineer]];
            squad = elites[random.Next(elites.Length)];
        }
        else if (act == 1 && site.Column == 0) squad = [Content.Patrol, Content.Spotter];
        else
        {
            EnemyDef[][] choices = act == 1
                ? [[Content.Spotter, Content.Sniper], [Content.Enforcer, Content.Patrol], [Content.Controller, Content.Pusher]]
                : [[Content.Spotter, Content.Sniper, Content.Enforcer], [Content.Commander, Content.Patrol, Content.Sniper],
                   [Content.Controller, Content.Pusher, Content.Patrol], [Content.Reinforcer, Content.Enforcer, Content.Patrol],
                   [Content.Engineer, Content.Enforcer, Content.Spotter]];
            squad = choices[random.Next(choices.Length)];
        }
        if (!finale && act >= 4 && (boss || elite || site.Column >= 3)) squad = [.. squad, Content.Patrol];
        if (!finale && alertTier >= 2) squad = [.. squad, Content.Patrol];
        int rank = Math.Min(act, RunState.MainActCount) - 1;
        return squad.Select((definition, i) =>
        {
            bool lead = boss && i == 0;
            return definition with
            {
                Name = lead ? site.Name : definition.Name,
                Hp = definition.Hp + rank * (lead ? 5 : 2) + Math.Min(alertTier, 2) * 2 + (lead && alertTier >= 3 ? 8 : 0) +
                    (flags.Contains("pursuit") && elite ? 3 : 0) - (flags.Contains("sabotage") && lead ? 10 : 0),
                Routine = definition.Routine.Select(step => step.Kind is EnemyActionKind.Attack or EnemyActionKind.Push
                    ? step with { Power = step.Power + (rank >= 3 ? 1 : 0) } : step).ToArray()
            };
        }).ToArray();
    }
}
