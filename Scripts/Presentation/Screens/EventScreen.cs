using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>A contact: one story beat and a set of explicit choices.</summary>
public partial class EventScreen : Screen
{
    protected override void Build()
    {
        var run = Run;
        var page = Page(14);
        page.AddChild(RunBar.Build(Game, "Contact"));
        page.AddChild(Ui.Label("A moment between patrols.", UiTheme.Title));
        var story = Ui.Label(run.EventStory, UiTheme.Muted, true);
        story.AddThemeFontSizeOverride("font_size", Palette.Size(22));
        page.AddChild(story);
        page.AddChild(Ui.Spacer(0, 6));

        var choices = Ui.HBox(18);
        int number = 1;
        foreach (var choice in run.EventChoices)
        {
            var option = choice;
            bool affordable = run.Funds >= choice.Cost;
            choices.AddChild(Ui.Panel(Ui.VBox(10,
                Ui.Label($"0{number++}", UiTheme.Accent),
                Ui.Label(choice.Title, UiTheme.Heading, true),
                Ui.Label(choice.Detail, UiTheme.Muted, true),
                Ui.Spacer(),
                Ui.Button("event-" + choice.Id, choice.Cost > 0 ? $"CHOOSE / {choice.Cost} FUNDS" : "CHOOSE  >", () => Choose(option), UiTheme.Primary, affordable).Min(0, 44)))
                .Expand().Min(0, 300));
        }
        page.AddChild(choices);
        page.AddChild(Ui.Spacer());
        page.AddChild(Ui.Label("One decision. Its consequences stay with this run.", UiTheme.Muted));
    }

    private void Choose(EventChoice choice)
    {
        if (!choice.NeedsCard) { Game.Do(Run.ResolveEvent(choice.Id)); return; }
        bool upgrade = choice.Result.Upgrade;
        Game.Open(CardPicker.Create(upgrade ? "Choose a card to improve." : "Choose a card to remove.",
            upgrade ? "The preview shows the upgraded card. Only this copy changes." : $"This copy leaves your deck permanently. At least {RunState.MinDeck} cards must remain.",
            () => Run.Deck.Where(c => !upgrade || !c.Upgraded), upgrade, cardId => Game.Do(Run.ResolveEvent(choice.Id, cardId))));
    }
}
