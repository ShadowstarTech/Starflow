using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// Editors for bags, gear, and resets and events.
public sealed partial class MainWindow
{
    private void EditBags(Configuration cfg, Card card)
    {
        var kind = Belongings.Pick(card.Option, Belongings.BagKeys);
        Kind(cfg, card, "What", Belongings.BagKeys, Belongings.BagNames, kind);
        if (kind == Belongings.Item)
        {
            Number(cfg, "of It", card, 999_999, Belongings.Usual(kind));
            EditList(cfg, card, new ListSpec("Items", GameData.CarriedItems(), "Search your bags, or any item")
            {
                At = ListField.Extra, Exact = true, CanAll = true, More = GameData.Items, Name = Eval.ItemLabel,
                Blank = "Tick an item, or search for one.", Empty = "Your bags aren't loaded yet.",
            });
            ImGui.TextWrapped("Counts your bags, armoury, and what you wear. Retainers and the saddlebag don't count.");
            return;
        }
        if (kind == Belongings.Money) Number(cfg, "Gil", card, 999_999_999, Belongings.Usual(kind));
        else Number(cfg, "Free Slots", card, 140, Belongings.Usual(kind));
    }

    private void EditDailies(Configuration cfg, Card card, World here)
    {
        var index = Math.Max(0, Array.IndexOf(Dailies.Keys, Dailies.Of(card).Key));
        if (Ui.Combo("What", ref index, Dailies.Names, Dailies.Names.Length))
        {
            (card.Option, card.Value, card.Extra) = (Dailies.Keys[index], Dailies.All[index].Usual, string.Empty);
            cfg.Save();
        }
        var kind = Dailies.Of(card);
        Number(cfg, "How Many", card, kind.Max, kind.Usual);
        if (kind.Key == Dailies.Roulettes)
            EditList(cfg, card, new ListSpec("Roulettes", DailyReader.RouletteRows(), "Search: leveling, trials...")
                { At = ListField.Extra, Exact = true, Name = DailyReader.RouletteName, Blank = "Tick the ones you do." });
        ImGui.TextDisabled(kind.Hint);
        ImGui.TextDisabled("Right now: " + Dailies.Now(here, card) + ".");
    }

    private static void EditGear(Configuration cfg, Card card)
    {
        var kind = Belongings.Pick(card.Option, Belongings.GearKeys);
        Kind(cfg, card, "What", Belongings.GearKeys, Belongings.GearNames, kind);
        if (kind == Belongings.Bond) Number(cfg, "Pieces", card, 13, Belongings.Usual(kind));
        else Number(cfg, "Percent", card, 100, Belongings.Usual(kind));
        ImGui.TextDisabled(kind == Belongings.Bond ? "Pieces you can take materia from." : "The most worn piece you have on.");
    }

    // The rule for one kind makes no sense for another, so a change starts it over.
    private static void Kind(Configuration cfg, Card card, string label, string[] keys, string[] names, string now)
    {
        var index = Array.IndexOf(keys, now);
        if (!Ui.Combo(label, ref index, names, names.Length)) return;
        card.Option = keys[index];
        card.Value = Belongings.Usual(card.Option);
        cfg.Save();
    }

    private static readonly System.Collections.Generic.IReadOnlyList<ListItem> TimeRows = [.. GameTimes.All.Select(t => new ListItem(t.Key, t.Label, t.Group, t.Hint))];

    private void EditGameTime(Configuration cfg, Card card, World here)
    {
        Choice(cfg, "When", GameTimes.WhenKeys, GameTimes.WhenNames, v => card.Option = v, card.Option.Length == 0 ? GameTimes.Soon : card.Option);
        var minutes = GameTimes.Minutes(card);
        if (ImGui.SliderInt(card.Option == GameTimes.On ? "Minutes After" : "Minutes Before", ref minutes, 1, 180)) { card.Number = Math.Clamp(minutes, 1, 1440); cfg.Save(); }
        if (card.Option == GameTimes.On) Ui.Tip("For resets, GATEs, and the Cactpot drawing. Ocean fishing, the Fashion Report, and the housing lottery count for as long as they are open.");
        EditList(cfg, card, new ListSpec("Resets and Events", TimeRows, string.Empty)
        {
            Open = true, Name = GameTimes.Label,
            Now = i => GameTimes.Matches(new Card { Value = i.Key, Option = card.Option, Number = card.Number }, here.Unix, here.HomeRegion),
        });
        ImGui.TextWrapped("Next: " + GameTimes.Now(card, here.Unix, here.HomeRegion) + ".");
    }

    private void EditWeather(Configuration cfg, Card card, World here)
    {
        string[] keys = [string.Empty, Eval.Soon], names = ["Now", "Coming Up"];
        Choice(cfg, "When", keys, names, v => card.Option = v, card.Option);
        if (card.Option == Eval.Soon)
        {
            var minutes = card.Number > 0 ? card.Number : Eval.WeatherMinutes;
            if (ImGui.SliderInt("Minutes Before", ref minutes, 1, 180)) { card.Number = Math.Clamp(minutes, 1, 180); cfg.Save(); }
            ImGui.TextWrapped(here.WeatherAhead.Count == 0 ? "There is no forecast for this zone." : "Next here: " + string.Join(", ", here.WeatherAhead.Take(4).Select(a => $"{a.Weather} in {a.Minutes} min")) + ".");
        }
        EditList(cfg, card, new ListSpec("Weather", GameData.WeatherRows(), "Search: rain, snow, clear...") { Here = Named(here.Weather), Typed = card.Option == Eval.Soon ? "Clear Skies | Rain | /regex/" : "Clear Skies | Rain | 7 | /regex/" });
    }
}
