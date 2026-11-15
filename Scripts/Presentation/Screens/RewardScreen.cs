using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>After a fight: what was earned, and one card to requisition (or none).</summary>
public partial class RewardScreen : Screen
{
    protected override void Build()
    {
        var run = Run;
        var page = Page(14);
        page.AddChild(RunBar.Build(Game, "Operation complete"));
        page.AddChild(Ui.Label(run.Rewards.Count > 0 ? "Requisition one card." : "Operation complete.", UiTheme.Title));
        page.AddChild(Ui.Label(run.RewardNote, UiTheme.Muted, true));
        page.AddChild(Ui.Spacer());

        var offers = Ui.HBox(36);
        offers.Alignment = BoxContainer.AlignmentMode.Center;
        for (int i = 0; i < run.Rewards.Count; i++)
        {
            int index = i;
            var offer = run.Rewards[i];
            var card = new Card(0, offer.Card, offer.Upgraded);
            offers.AddChild(Ui.VBox(10,
                CardView.Create("reward-card-" + i, card, () => Claim(index), 280, 250),
                Ui.Label(offer.Card.Faction is { } owner ? Content.Faction(owner).Name.ToUpperInvariant() : "SHARED", UiTheme.Tag),
                Ui.Label(Content.RulesText(card), wrap: true).Min(280, 96),
                Ui.Button("reward-" + i, "ADD TO DECK  >", () => Claim(index), UiTheme.Primary).Min(0, 44)));
        }
        page.AddChild(offers);
        page.AddChild(Ui.Spacer());
        page.AddChild(Ui.HBox(12,
            Ui.Label($"Organisation {run.Hp}/{run.MaxHp}. Troops return at full strength next fight.", UiTheme.Muted).Expand(),
            Ui.Button("reward-skip", run.Rewards.Count > 0 ? "SKIP / KEEP CURRENT DECK" : "CONTINUE  >", () => Claim(null),
                run.Rewards.Count > 0 ? "" : UiTheme.Primary).Min(320, 46)));
    }

    private void Claim(int? index) => Game.Do(Run.ClaimReward(index));
}
