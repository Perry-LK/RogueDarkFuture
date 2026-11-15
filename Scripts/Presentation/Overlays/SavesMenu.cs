using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>The three autosaved run slots: resume one or abandon it.</summary>
public partial class SavesMenu : Overlay
{
    protected override void Build()
    {
        var entries = Game.ListSaves();
        var body = Sheet("Run slots", "Continue a campaign.", 860);
        body.AddChild(Ui.Label($"{entries.Count}/{RunSaveStore.Slots} slots in use. Runs autosave when you enter an operation.", UiTheme.Muted));
        if (entries.Count == 0) body.AddChild(Ui.Label("No active runs. Start a new one from the main menu.", UiTheme.Muted));
        foreach (var entry in entries)
        {
            string id = entry.RunId;
            Control summary;
            if (entry.Snapshot is { } saved)
            {
                var faction = Content.Faction(saved.Faction);
                summary = Ui.HBox(16,
                    Ui.Icon(Emblems.Of(faction.Id), 52, Palette.Faction(faction.Id).Lightened(.3f)),
                    Ui.VBox(2,
                        Ui.Label($"{faction.Leader.Name}  /  {RunState.ActTitle(saved.Act)}", UiTheme.Sub),
                        Ui.Label($"{saved.Hp} HP   {saved.Funds} funds   {saved.CompletedActs.Length}/{RunState.MainActCount} districts   {saved.Doctrines.Length} doctrines   {entry.Modified.ToLocalTime():g}", UiTheme.Muted)).Expand(),
                    Ui.Button("save-resume-" + id, "RESUME", () => Game.LoadRun(id), UiTheme.Primary).Min(130, 42));
            }
            else summary = Ui.HBox(16, Ui.Label("Unreadable save: " + entry.Error, UiTheme.Warn, true));
            var row = (HBoxContainer)summary;
            row.AddChild(Ui.Button("save-abandon-" + id, "ABANDON", () => Game.Open(ConfirmDialog.Create("Abandon this run?",
                "This permanently removes only the selected run. Abandoning awards no XP. Your unlocked collection is preserved.",
                "ABANDON RUN", () => { Game.AbandonRun(id); Game.TopOverlay?.Refresh(); })), UiTheme.Danger).Min(130, 42));
            body.AddChild(Ui.Panel(row, UiTheme.Inset));
        }
        body.AddChild(Footer(CloseButton("BACK")));
    }
}
