using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// New Scene: tick what should change, and it becomes one flow you switch on and off.
public sealed partial class MainWindow
{
    private readonly HashSet<string> sceneParts = new(StringComparer.Ordinal);
    private string sceneName = string.Empty;
    private bool sceneButton = true;

    private void OpenScene()
    {
        side = Side.Scene;
        selectedCard = null;
        sceneParts.Clear();
        sceneName = string.Empty;
    }

    private void DrawScene(Configuration cfg)
    {
        ImGui.TextColored(Teal, "New Scene");
        ImGui.SameLine();
        if (ImGui.SmallButton("Close")) side = Side.Card;
        ImGui.TextWrapped("Several changes in one switch. Everything goes back together when you switch it off.");
        ImGui.Separator();
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##sceneName", "Name, such as Cozy Night", ref sceneName, 60);
        foreach (var part in Scenes.Parts)
        {
            var on = sceneParts.Contains(part.Key);
            if (ImGui.Checkbox(part.Label, ref on)) { if (on) sceneParts.Add(part.Key); else sceneParts.Remove(part.Key); }
            Ui.Tip(part.Hint);
        }
        ImGui.Separator();
        ImGui.Checkbox("Add a Quick Button", ref sceneButton);
        Ui.Tip("A button on your screen that switches the scene on and off.");
        if (sceneParts.Count == 0) ImGui.BeginDisabled();
        if (ImGui.Button("Create Scene"))
        {
            var flow = Scenes.Make(sceneName, sceneParts);
            Add(cfg, flow);
            // Starting one scene ends the one before.
            if (!Scenes.IsOne(cfg.FoldersOne, Scenes.Folder)) cfg.FoldersOne.Add(Scenes.Folder);
            if (sceneButton)
            {
                if (QuickButtons.Find(cfg.Quick, flow.Id) is null) QuickButtons.Set(cfg.Quick, flow.Id, QuickButtons.Switch);
                cfg.ShowQuick = true;
            }
            cfg.Save();
            side = Side.Card;
            selectedCard = (flow.Cards.Find(c => Catalog.Missing(c) is not null) ?? flow.Cards[^1]).Id;
        }
        if (sceneParts.Count == 0) ImGui.EndDisabled();
        ImGui.TextWrapped("Scenes go in their own folder, where only one is on at a time. A Switch a Flow card can start one from another flow.");
    }
}
