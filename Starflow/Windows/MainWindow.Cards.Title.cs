using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editor for the Custom Title card.
public sealed partial class MainWindow
{
    private static void EditTitle(Configuration cfg, Card card, World here)
    {
        Text(cfg, "Title", v => card.Value = v, card.Value, "Venue Host, or {jobname}");
        if (Tokens.Fill(card.Value, here).Trim().Length > Titles.Max) ImGui.TextColored(Amber, $"Cut to {Titles.Max} characters.");

        var (color, glow) = Titles.Colors(card.Extra);
        color = Color(cfg, "Color", color, new Vector3(1, 1, 1), c => card.Extra = Titles.Pack(c, glow));
        Color(cfg, "Glow", glow, new Vector3(0.35f, 0.75f, 0.7f), c => card.Extra = Titles.Pack(color, c));
        var above = card.Flag;
        if (ImGui.Checkbox("Above Your Name", ref above)) { card.Flag = above; cfg.Save(); }

        // Honorific is only offered while it's there, or when the card already uses it.
        var honorific = Titles.ByHonorific(card);
        if (honorific || Bridges.PluginLoaded("Honorific"))
            Choice(cfg, "Shown By", Titles.Keys, Titles.Names, v => card.Option = v, honorific ? Titles.Honorific : Titles.Own);
        ImGui.TextWrapped(honorific
            ? "Honorific shows it. Players who sync with you may see it too. When the flow stops, your own Honorific title comes back."
            : "Only you see it. It needs your own name and title to be shown in the game's Display Name Settings. The old title comes back when the flow stops.");
        TokenHint(card.Value, here);
    }

    // A color that can also be left as the usual one.
    private static Vector3? Color(Configuration cfg, string label, Vector3? now, Vector3 first, System.Action<Vector3?> set)
    {
        var on = now is not null;
        if (ImGui.Checkbox($"##{label}on", ref on))
        {
            now = on ? first : null;
            set(now);
            cfg.Save();
        }
        ImGui.SameLine();
        if (now is not { } color)
        {
            ImGui.TextDisabled($"{label}: Usual");
            return now;
        }
        if (!ImGui.ColorEdit3(label, ref color, ImGuiColorEditFlags.NoInputs)) return now;
        set(color);
        cfg.Save();
        return color;
    }
}
