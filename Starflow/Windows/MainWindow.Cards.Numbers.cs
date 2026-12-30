using System;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Numbers and times you pick instead of type. Every card that compares a number or a clock uses these.
public sealed partial class MainWindow
{
    // What a blank count means on the cards that allow one.
    private const string Any = ">=1";

    // most is the highest number that makes sense. start is what the picker begins with. words are the card's own, such as "packed", and come first in the list.
    // percent: the number can be a share of the maximum too.
    private static void Number(Configuration cfg, string label, Card card, int most, string start = Any, string[]? words = null, string[]? wordNames = null, bool percent = false)
    {
        var text = (card.Value ?? string.Empty).Trim();
        var word = words is null ? -1 : Array.IndexOf(words, text.ToLowerInvariant());
        var rule = NumberRule.Parse(text);
        // Blank on a card that needs a number, or written in a way there is no pick for, so it is left as it is.
        if (word < 0 && rule is null && (text.Length > 0 || start != Any))
        {
            Text(cfg, label, v => card.Value = v, card.Value ?? string.Empty, start);
            if (ImGui.SmallButton("Pick a Number Instead")) Set(NumberRule.Parse(start)!);
            return;
        }
        var skip = words?.Length ?? 0;
        rule ??= NumberRule.Parse(start)!;

        string[] names = words is null ? NumberRule.WayNames : [.. wordNames!, .. NumberRule.WayNames];
        var at = word >= 0 ? word : skip + Array.IndexOf(NumberRule.Ways, rule.Way);
        ImGui.SetNextItemWidth(skip > 0 ? 170 : 125);
        if (Ui.Combo($"##way{label}", ref at, names, names.Length))
        {
            if (at < skip) { card.Value = words![at]; cfg.Save(); }
            else Set(rule.As(NumberRule.Ways[at - skip]));
            return;
        }
        if (word < 0)
        {
            var cap = rule.Percent ? 100 : most;
            Box("a", rule.A, n => Set(rule with { A = Math.Min(n, cap) }));
            if (rule.Way == NumberRule.Between)
            {
                Next(ImGui.CalcTextSize("to").X);
                ImGui.TextUnformatted("to");
                Box("b", rule.B, n => Set(rule with { B = Math.Min(n, cap) }));
            }
            if (percent)
            {
                string[] units = ["Points", "% of Max"];
                var unit = rule.Percent ? 1 : 0;
                Next(100);
                ImGui.SetNextItemWidth(100);
                if (Ui.Combo($"##unit{label}", ref unit, units, units.Length))
                    Set(rule with { Percent = unit == 1, A = unit == 1 ? Math.Min(rule.A, 100) : rule.A, B = unit == 1 ? Math.Min(rule.B, 100) : rule.B });
            }
        }
        Next(ImGui.CalcTextSize(label).X);
        ImGui.TextUnformatted(label);

        void Set(NumberRule to) { card.Value = to.Write(); cfg.Save(); }

        void Box(string id, int now, Action<int> set)
        {
            // Room for the number and its two buttons.
            var width = 60 + ImGui.CalcTextSize(rule.Percent ? "100" : most.ToString(System.Globalization.CultureInfo.InvariantCulture)).X;
            Next(width);
            ImGui.SetNextItemWidth(width);
            var n = now;
            if (ImGui.InputInt($"##{id}{label}", ref n) && n != now) set(Math.Max(0, n));
        }
    }

    // How hard a hit has to be: blank for any, 5000, or 10%.
    private static void EditHit(Configuration cfg, Card card)
    {
        string[] ways = ["Any Hit", "At Least This Much HP", "At Least This % of Your HP"];
        var rule = NumberRule.Parse(card.Value);
        var way = rule is null ? 0 : rule.Percent ? 2 : 1;
        if (Ui.Combo("How Hard", ref way, ways, ways.Length))
        {
            card.Value = way switch { 1 => "5000", 2 => "10%", _ => string.Empty };
            cfg.Save();
            return;
        }
        if (rule is null) return;
        var amount = rule.A;
        if (!(rule.Percent ? ImGui.SliderInt("Percent", ref amount, 1, 100) : ImGui.InputInt("HP Lost", ref amount, 500))) return;
        amount = Math.Clamp(amount, 1, rule.Percent ? 100 : 9_999_999);
        card.Value = rule.Percent ? $"{amount}%" : amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        cfg.Save();
    }

    // One time of day, in minutes since midnight.
    internal static bool Clock(string label, ref int minutes)
    {
        const ImGuiSliderFlags clamp = ImGuiSliderFlags.AlwaysClamp;
        var (hour, minute) = (minutes / 60 % 24, minutes % 60);
        ImGui.SetNextItemWidth(44);
        var changed = ImGui.DragInt($"##h{label}", ref hour, 0.1f, 0, 23, "%02d", clamp);
        Ui.Tip("Hour, from 0 to 23. Drag it, or double-click to type.");
        ImGui.SameLine(0, 3);
        ImGui.TextUnformatted(":");
        ImGui.SameLine(0, 3);
        ImGui.SetNextItemWidth(44);
        changed |= ImGui.DragInt($"##m{label}", ref minute, 0.25f, 0, 59, "%02d", clamp);
        Ui.Tip("Minutes. Drag it, or double-click to type.");
        ImGui.SameLine();
        ImGui.TextUnformatted(label);
        if (changed) minutes = Math.Clamp(hour, 0, 23) * 60 + Math.Clamp(minute, 0, 59);
        return changed;
    }

    private static bool Hours(ref int from, ref int to)
    {
        var changed = Clock("From", ref from);
        Next(150);
        changed |= Clock("Until", ref to);
        if (from % 1440 == to % 1440) ImGui.TextDisabled("The same time twice is all day.");
        else if (from % 1440 > to % 1440) ImGui.TextDisabled("Runs past midnight, into the next morning.");
        return changed;
    }

    private static void EditClock(Configuration cfg, Card card, World here)
    {
        const string start = "18:00-06:00";
        if (ClockRange.Parse(card.Value) is not { } range)
        {
            Text(cfg, "Range", v => card.Value = v, card.Value, start);
            if (ImGui.SmallButton("Pick the Hours Instead")) { card.Value = start; cfg.Save(); }
            return;
        }
        string[] clocks = ["Your Local Time", "Eorzea Time"];
        var which = range.Eorzea ? 1 : 0;
        if (Ui.Combo("Clock", ref which, clocks, clocks.Length)) Save(range with { Eorzea = which == 1 });
        var (from, to) = (range.From, range.To);
        if (Hours(ref from, ref to)) Save(range with { From = from, To = to });
        ImGui.TextDisabled($"Now: {(range.Eorzea ? $"{here.EorzeaHour:00}:{here.EorzeaMinute:00} in Eorzea" : $"{DateTime.Now:HH:mm} your time")}.");

        void Save(ClockRange to) { card.Value = to.Write(); cfg.Save(); }
    }
}
