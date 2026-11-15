using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>A district milestone: adopt one doctrine for the rest of the run, or decline them all.</summary>
public partial class DoctrineScreen : Screen
{
    protected override void Build()
    {
        var run = Run;
        var page = Page(14);
        page.AddChild(RunBar.Build(Game, "District liberated"));
        page.AddChild(Ui.Label($"{RunState.ActTitle(run.Act)[4..]} is yours. Choose how you fight on.", UiTheme.Title));
        bool united = run.CompletedActs.Count >= RunState.MainActCount;
        page.AddChild(Ui.Label((run.DoctrinePicks > 1 ? "Choose two doctrines, one at a time. " : "") +
            "A doctrine lasts for the rest of this run. Every one has a cost, and you may decline.", UiTheme.Muted, true));
        if (united) page.AddChild(Ui.Label(RunState.UnitedCityText, UiTheme.Accent, true));

        var offers = Ui.HBox(20);
        foreach (var doctrine in run.DoctrineOffers)
        {
            string id = doctrine.Id;
            var origin = Ui.Label(doctrine.Faction is { } owner ? Content.Faction(owner).Name.ToUpperInvariant() : "SHARED DOCTRINE", UiTheme.Tag);
            if (doctrine.Faction is { } faction) origin.AddThemeColorOverride("font_color", Palette.Faction(faction).Lightened(.3f));
            offers.AddChild(Ui.Panel(Ui.VBox(12,
                origin,
                Ui.Label(doctrine.Name, UiTheme.Heading, true),
                Ui.Rule(),
                Ui.Label("GAIN", UiTheme.Tag),
                Ui.Label(doctrine.Boon, wrap: true),
                Ui.Label("COST", UiTheme.Tag),
                Ui.Label(doctrine.Cost, UiTheme.Warn, true),
                Ui.Spacer(),
                Ui.Button("doctrine-" + id, "ADOPT  >", () => Game.Do(run.ChooseDoctrine(id)), UiTheme.Primary).Min(0, 46))).Expand().Min(0, 360));
        }
        page.AddChild(Ui.Spacer(0, 8));
        page.AddChild(offers);
        page.AddChild(Ui.Spacer());
        var owned = run.Doctrines.Count == 0 ? "No doctrines adopted yet." : "Adopted: " + string.Join(", ", run.Doctrines.Select(d => Content.Doctrine(d).Name)) + ".";
        page.AddChild(Ui.HBox(12, Ui.Label(owned, UiTheme.Muted).Expand(),
            Ui.Button("doctrine-decline", "HOLD COURSE / DECLINE", () => Game.Do(run.ChooseDoctrine(null))).Min(320, 46)));
    }
}
