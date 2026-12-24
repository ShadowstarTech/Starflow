using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;

namespace Starflow.Windows;

// Card editor: condition cards (jobs, roles, party, schedule, housing).
public sealed partial class MainWindow
{
    private static void EditChance(Configuration cfg, FlowItem flow, Card card)
    {
        var percent = Chances.Percent(card);
        if (ImGui.SliderInt("Chance", ref percent, 1, 100, "%d%%")) { card.Number = Math.Clamp(percent, 1, 100); cfg.Save(); }
        var again = card.WaitMs > 0;
        var alone = Chances.Alone(flow, card.Section);
        if (ImGui.Checkbox("Roll Again", ref again)) { card.WaitMs = again ? 60_000 : 0; cfg.Save(); }
        if (again) Seconds(cfg, "Every", card.WaitMs / 1000f, 1, 86400, v => card.WaitMs = (int)MathF.Round(v * 1000));
        ImGui.TextWrapped(alone ? "It rolls on its own, so it needs Roll Again. To roll when something happens, add another card and match all of them."
            : "Rolls once when the other cards come true. That roll stands until one of them is false again.");
        if (again) ImGui.TextWrapped("Each roll replaces the one before, so a miss can stop a flow that is on.");
    }

    private void EditJobs(Configuration cfg, Card card, World here)
    {
        MatchText(cfg, "Jobs", v => card.Value = v, card.Value, "WHM | SCH, names, or /regex/");
        if (here.JobAbbr.Length > 0 && Ui.Current($"{here.JobName} ({here.JobAbbr})", id: "job"))
        {
            card.Value = AddWord(card.Value, here.JobAbbr);
            cfg.Save();
        }
        ImGui.TextDisabled("True when you are any of the ticked jobs.");
        var picked = Words(card.Value);
        var changed = false;
        foreach (var role in GameData.RoleOrder)
        {
            var jobs = GameData.Jobs().Where(j => j.Role == role).ToList();
            if (jobs.Count == 0) continue;
            if (!ImGui.TreeNodeEx(role + "##jobs", ImGuiTreeNodeFlags.DefaultOpen)) continue;
            var col = 0;
            foreach (var job in jobs)
            {
                var on = picked.Contains(job.Abbr);
                var jobLabel = $"{job.Abbr}  {job.Name}";
                if (col++ > 0) Ui.Next(Ui.CheckWidth(jobLabel));
                if (ImGui.Checkbox($"{jobLabel}##{job.Abbr}", ref on))
                {
                    if (on) picked.Add(job.Abbr); else picked.Remove(job.Abbr);
                    changed = true;
                }
            }
            ImGui.TreePop();
        }
        if (changed) { card.Value = string.Join('|', picked); cfg.Save(); }
    }

    private static void EditRoles(Configuration cfg, Card card, World here)
    {
        var picked = Words(card.Value);
        var changed = false;
        for (var i = 0; i < Catalog.Roles.Length; i++)
        {
            if (i > 0) Ui.Next(Ui.CheckWidth(Catalog.Roles[i]));
            var on = picked.Contains(Catalog.Roles[i]);
            if (!ImGui.Checkbox(Catalog.Roles[i] + "##role", ref on)) continue;
            if (on) picked.Add(Catalog.Roles[i]); else picked.Remove(Catalog.Roles[i]);
            changed = true;
        }
        if (changed) { card.Value = string.Join('|', Catalog.Roles.Where(picked.Contains)); cfg.Save(); }
        if (here.Role.Length > 0 && Ui.Current(here.Role, id: "role")) { card.Value = here.Role; cfg.Save(); }
        ImGui.TextDisabled("True when your role is any of the ticked ones.");
    }

    // One card for party size. A band, or a custom count that may include your chocobo and pet.
    private static void EditParty(Configuration cfg, Card card)
    {
        var at = card.Type == CardType.Party ? PartyBands.Length - 1 : Math.Max(0, Array.IndexOf(PartyBands, (card.Value ?? string.Empty).Trim().ToLowerInvariant()));
        if (Ui.Combo("Size", ref at, PartyBandNames, PartyBandNames.Length))
        {
            if (at == PartyBands.Length - 1)
            {
                card.Type = CardType.Party;
                card.Value = ">=2";
            }
            else
            {
                card.Type = CardType.Group;
                card.Value = PartyBands[at];
            }
            cfg.Save();
        }
        if (card.Type != CardType.Party)
        {
            ImGui.TextDisabled("Alliance zones count as alliance.");
            return;
        }
        Text(cfg, "Count", v => card.Value = v, card.Value ?? string.Empty, ">=4  <8  =1  1-4");
        var pets = card.Option == "pets";
        if (ImGui.Checkbox("Count My Chocobo and Pet", ref pets)) { card.Option = pets ? "pets" : string.Empty; cfg.Save(); }
        ImGui.TextDisabled("Tick to count your chocobo or pet too.");
    }

    private static string DayChecks(string current, out bool changed)
    {
        changed = false;
        var set = (current ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(d => d.ToLowerInvariant())
            .SelectMany(d => d switch
            {
                "weekend" => new[] { "sat", "sun" },
                "weekday" or "weekdays" => new[] { "mon", "tue", "wed", "thu", "fri" },
                _ => new[] { d[..Math.Min(3, d.Length)] },
            })
            .ToHashSet();
        var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        for (var i = 0; i < DayNames.Length; i++)
        {
            var label = char.ToUpperInvariant(DayNames[i][0]) + DayNames[i][1..];
            if (i > 0)
            {
                ImGui.SameLine();
                var width = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;
                if (ImGui.GetCursorScreenPos().X + width > right) ImGui.NewLine();
            }
            var on = set.Contains(DayNames[i]);
            if (!ImGui.Checkbox(label + "##day", ref on)) continue;
            if (on) set.Add(DayNames[i]); else set.Remove(DayNames[i]);
            changed = true;
        }
        return string.Join(',', DayNames.Where(set.Contains));
    }

    private void EditSchedule(Configuration cfg, Card card)
    {
        Match.TryParseSchedule(card.Value, out var s);
        var mode = Math.Max(0, Array.IndexOf(Catalog.ScheduleModes, s.Mode));
        var changed = Ui.Combo("Repeat", ref mode, Catalog.ScheduleModes, Catalog.ScheduleModes.Length);
        var kind = Catalog.ScheduleModes[mode];
        var days = s.Days;
        var from = s.From == default ? DateTime.Today.ToString("yyyy-MM-dd") : s.From.ToString("yyyy-MM-dd");
        var to = s.To == default ? from : s.To.ToString("yyyy-MM-dd");
        var range = s.HasTime ? $"{s.Start / 60:00}:{s.Start % 60:00}-{s.End / 60:00}:{s.End % 60:00}" : string.Empty;

        if (kind == "weekly")
        {
            days = DayChecks(days, out var dayChanged);
            changed |= dayChanged;
            if (days.Length == 0) days = "sat,sun";
        }
        if (kind == "once")
        {
            changed |= ImGui.InputText("From Date", ref from, 10);
            changed |= ImGui.InputText("To Date", ref to, 10);
        }
        if (kind != "always")
        {
            changed |= ImGui.InputTextWithHint("Hours", "blank is all day, or 20:00-23:00", ref range, 16);
            ImGui.TextDisabled("Your local time. A time past midnight counts for the day it started.");
        }

        if (changed)
        {
            var time = range.Trim().Length > 0 ? " " + range.Trim() : string.Empty;
            card.Value = kind switch
            {
                "daily" => "daily" + time,
                "weekly" => $"weekly {days}{time}",
                "once" => $"once {from.Trim()}{(to.Trim().Length > 0 && to.Trim() != from.Trim() ? ".." + to.Trim() : string.Empty)}{time}",
                _ => "always",
            };
            cfg.Save();
        }
        Text(cfg, "Text", v => card.Value = v, card.Value, "weekly sat,sun 18:00-02:00");
        var ok = Match.TryParseSchedule(card.Value, out _);
        if (!ok) ImGui.TextColored(Red, "Not a schedule Starflow can read.");
        else ImGui.TextDisabled(Match.Schedule(DateTime.Now, card.Value) ? "Inside the window now." : "Outside the window now.");
    }

    private void EditHousing(Configuration cfg, Card card, World here)
    {
        AddressSpec.TryParse(card.Value, out var kind, out var district, out var ward, out var plot, out var room, out var sub);
        var changed = false;
        var k = Math.Max(0, Array.IndexOf(AddressSpec.Kinds, kind));
        changed |= Ui.Combo("Kind", ref k, AddressSpec.Kinds, AddressSpec.Kinds.Length);
        string[] districts = ["(any district)", .. AddressSpec.Districts];
        var d = Math.Max(0, Array.IndexOf(districts, district));
        changed |= Ui.Combo("District", ref d, districts, districts.Length);
        changed |= ImGui.InputInt("Ward", ref ward);
        var kindName = AddressSpec.Kinds[k];
        var hasPlot = kindName is "House" or "Chamber";
        if (hasPlot) changed |= ImGui.InputInt("Plot", ref plot);
        if (kindName is "Apartment" or "Chamber") changed |= ImGui.InputInt(kindName == "Apartment" ? "Apartment" : "Room", ref room);
        if (hasPlot && plot > 0)
            ImGui.TextDisabled(plot > 30 ? "Plot 31-60: in the subdivision." : "Plot 1-30: in the main ward.");
        else
        {
            changed |= ImGui.Checkbox("Subdivision", ref sub);
            ImGui.TextDisabled(kindName == "Apartment" ? "Tick for the subdivision's apartment building." : "Tick for the ward's second half.");
        }
        ImGui.TextDisabled("0 is any.");
        if (changed)
        {
            card.Value = AddressSpec.Encode(kindName, d == 0 ? string.Empty : districts[d], Math.Clamp(ward, 0, 30), Math.Clamp(plot, 0, 60), Math.Max(0, room), sub);
            cfg.Save();
        }

        if (here.Housing.InWard && Ui.Current(here.Housing.Line(), id: "house"))
        {
            var h = here.Housing;
            var name = h.Kind switch
            {
                Residence.House => "House",
                Residence.Apartment => "Apartment",
                Residence.Chamber => "Chamber",
                _ => "Any",
            };
            card.Value = AddressSpec.Encode(name, h.District, h.Ward, h.Plot, h.Room, h.Subdivision);
            cfg.Save();
        }
    }
}
