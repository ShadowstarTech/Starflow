using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Import: a share code, a flow as JSON, or another plugin's format.
public sealed partial class MainWindow
{
    private void DrawImport(Configuration cfg)
    {
        ImGui.TextUnformatted("Import");
        ImGui.RadioButton("Starflow", ref importKind, 0);
        ImGui.SameLine();
        ImGui.RadioButton("AndThen", ref importKind, 1);
        ImGui.SameLine();
        ImGui.RadioButton("StatusShift", ref importKind, 2);
        ImGui.TextDisabled(importKind switch
        {
            1 => "Paste AndThen rule JSON or an AT1. code. Rules come in off, with Keep.",
            2 => "Paste StatusShift rule JSON, its whole config, or an SS1. code. Rules come in off.",
            _ => "Paste an SF1. share code, a game macro, one flow as JSON, or a list. They come in off.",
        });
        Ui.Paragraph("##import", "Paste it here, or use the button below.", ref importText, 64000, new Vector2(-1, 160));
        var paste = ImGui.Button("Paste and Import");
        Ui.Tip("Takes what you last copied. A share code or JSON is spotted on its own.");
        if (paste)
        {
            importText = (ImGui.GetClipboardText() ?? string.Empty).Trim();
            importKind = importText.StartsWith("AT1.", StringComparison.OrdinalIgnoreCase) ? 1
                : importText.StartsWith("SS1.", StringComparison.OrdinalIgnoreCase) ? 2
                : importText.StartsWith(Share.CodePrefix, StringComparison.OrdinalIgnoreCase) ? 0 : importKind;
        }
        ImGui.SameLine();
        if (ImGui.Button("Import##go") || paste)
        {
            List<FlowItem> flows;
            string message;
            var ok = importKind switch
            {
                1 => Importers.TryAndThen(importText, out flows, out message),
                2 => Importers.TryStatusShift(importText, out flows, out message),
                _ when MacroText.Looks(importText) => FromMacro(importText, out flows, out message),
                _ => Share.TryRead(importText, out flows, out message),
            };
            if (ok)
            {
                FlowSwitch.Renew(flows);
                foreach (var flow in flows)
                {
                    flow.Enabled = false;
                    cfg.Flows.Add(flow);
                }
                SavedLists.Arrive(cfg.Lists, flows);
                var templates = 0;
                if (importKind == 2)
                {
                    foreach (var body in Importers.StatusShiftTemplates(importText))
                    {
                        if (cfg.CommentTemplates.Contains(body)) continue;
                        cfg.CommentTemplates.Add(body);
                        templates++;
                    }
                }
                cfg.Save();
                importMsg = importKind == 0 ? $"Imported {flows.Count}. They are off." : message;
                if (templates > 0) importMsg += $" Added {templates} search comment template{(templates == 1 ? string.Empty : "s")}.";
                importText = string.Empty;
                if (flows.Count > 0)
                {
                    selectedId = flows[^1].Id;
                    selectedCard = null;
                }
            }
            else importMsg = message;
        }
        ImGui.SameLine();
        if (ImGui.Button("Close")) side = Side.Card;
        if (importMsg.Length > 0) ImGui.TextWrapped(importMsg);
    }
}
