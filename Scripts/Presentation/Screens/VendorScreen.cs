using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>The Night Exchange: cards, supplies and two services (remove, refit).</summary>
public partial class VendorScreen : Screen
{
    protected override void Build()
    {
        var run = Run;
        var page = Page(10);
        page.AddChild(RunBar.Build(Game, "The Night Exchange"));
        page.AddChild(Ui.Label("No names. No credit. Your next combination is on the table.", UiTheme.Heading));

        var cards = Ui.HBox(14);
        var supplies = Ui.HBox(14);
        for (int i = 0; i < run.Shop.Count; i++)
        {
            int index = i;
            var offer = run.Shop[i];
            bool sold = run.Purchased.Contains(i);
            var buy = Ui.Button("buy-" + i, sold ? "SOLD" : $"{offer.Price} FUNDS", () => Game.Do(run.Purchase(index)), "", !sold && run.Funds >= offer.Price);
            if (offer.Kind == "card")
                cards.AddChild(Ui.VBox(6, CardView.Create("shop-card-" + i, new Card(0, Content.Card(offer.DefinitionId))), buy));
            else
            {
                var supply = Content.Supply(offer.DefinitionId);
                supplies.AddChild(Ui.VBox(6, Ui.Panel(Ui.HBox(12, Ui.Icon(Emblems.Of(supply), 40),
                    Ui.VBox(2, Ui.Label(supply.Name, UiTheme.Sub), Ui.Label(supply.Description, UiTheme.Muted, true)).Expand()), UiTheme.Inset).Min(300, 88), buy));
            }
        }
        page.AddChild(Ui.Label("CARDS", UiTheme.Tag));
        page.AddChild(cards);
        page.AddChild(Ui.Label($"SUPPLIES  /  BELT {run.Supplies.Count}/{run.SupplySlots}", UiTheme.Tag));
        page.AddChild(supplies);

        var services = Ui.HBox(12,
            Ui.Button("vendor-remove", $"REMOVE A CARD / {run.RemovalPrice}", () => Game.Open(CardPicker.Create("Choose a card to remove.",
                $"This copy leaves your deck permanently. At least {RunState.MinDeck} cards must remain.", () => run.Deck, false,
                id => Game.Do(run.RemoveCard(id)))), "", run.Deck.Count > RunState.MinDeck && run.Funds >= run.RemovalPrice).Min(250, 40),
            Ui.Button("vendor-refit", $"REFIT A CARD / {run.RefitPrice}", () => Game.Open(CardPicker.Create("Choose a card to upgrade.",
                "The preview shows the upgraded card. Only this copy changes.", () => run.Deck.Where(c => !c.Upgraded), true,
                id => Game.Do(run.RefitCard(id)))), "", run.Deck.Any(c => !c.Upgraded) && run.Funds >= run.RefitPrice).Min(250, 40));
        for (int i = 0; i < run.Supplies.Count; i++)
        {
            int slot = i;
            var supply = Content.Supply(run.Supplies[i]);
            services.AddChild(Ui.Button("sell-" + i, $"SELL {supply.Name.ToUpperInvariant()} / +{supply.Price / 2}", () => Game.Do(run.SellSupply(slot))).Min(0, 40));
        }
        page.AddChild(Ui.Label("SERVICES", UiTheme.Tag));
        page.AddChild(services);
        page.AddChild(Ui.Spacer());
        page.AddChild(Ui.HBox(12, Ui.Label("Leaving raises district alert by 1.", UiTheme.Muted).Expand(),
            Ui.Button("vendor-leave", "LEAVE THE EXCHANGE  >", () => Game.Do(run.LeaveVendor()), UiTheme.Primary).Min(320, 46)));
    }
}
