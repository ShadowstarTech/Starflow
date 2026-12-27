using System.Linq;
using static Starflow.CardTable;

namespace Starflow;

// When: things about your own character.
internal static class YouCards
{
    private const string Group = "You";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.State, "State", "Combat, GPose, build mode, and more", Group) with
        {
            Find = "mode duty party leader targeted afk",
            Gap = c => NeedsValue(c, "state"),
            Match = Eval.States,
            About = (w, c) => Eval.AnyWord("Targeted", c.Value) && w.Targeters.Count > 0 ? w.Targeters[0] : null,
            Chip = c => SavedLists.NameOf(c) is { Length: > 0 } list ? $"State: {list}" : Blank(c.Value) ? "State" : ValueList.Say(c.Value, c.All, StateTable.Label) + (Eval.Words(c.Value).Length > 3 ? " States" : string.Empty),
            Now = (w, _) => w.AllStates().ToList() is { Count: > 0 } now ? string.Join(", ", now.Select(StateTable.Label).Order()) : "nothing special",
        },
        CardInfo.When(CardType.GameWindow, "Game Window", "Inventory, map, Party Finder, and more", Group) with
        {
            Find = "open opened closed ui addon menu market board shop retainer pf mail",
            Reactive = true,
            Match = Eval.Windows,
            Gap = c => NeedsValue(c, "window"),
            Chip = c => SavedLists.NameOf(c) is { Length: > 0 } list ? $"Window Open: {list}" : Eval.Words(c.Value) is not { Length: > 0 } names ? "Game Window Open"
                : names.Length > 3 ? $"{ValueList.Say(c.Value, c.All)} Windows Open" : $"{string.Join(c.All ? " and " : " or ", names)} Open",
            Now = (w, _) => WindowTable.OpenNow(w.Windows) is { Count: > 0 } open ? "open: " + string.Join(", ", open) : "no windows open",
        },
        CardInfo.When(CardType.Job, "Job", "One or more jobs", Group) with
        {
            Match = (w, _, v) => Eval.Job(w, v),
            Chip = c => Listed("Job", c, "abbr"),
            Now = (w, _) => $"{w.JobName} ({w.JobAbbr}), level {w.Level}",
        },
        CardInfo.When(CardType.Role, "Role", "One or more roles", Group) with
        {
            Start = c => c.Value = "DPS",
            Match = (w, _, v) => Eval.Role(w, v),
            Chip = c => Listed("Role", c, "role"),
            Now = (w, _) => w.RoleType.Length > 0 ? w.RoleType : w.Role,
        },
        CardInfo.When(CardType.Level, "Level", "Above, below, or at a level", Group) with
        {
            Find = "compare",
            Start = c => c.Value = ">=1",
            Match = (w, _, v) => Match.Number(w.Level, v),
            Chip = c => $"Level {NumberRule.Say(Or(c.Value, ">=1"))}",
            Now = (w, _) => w.Level.ToString(),
        },
        CardInfo.When(CardType.Bags, "Bags", "Free slots, how many of an item, or gil", Group) with
        {
            Find = "inventory items space full money currency tomestone count potion food",
            Start = c => (c.Option, c.Value) = (Belongings.Free, Belongings.Usual(Belongings.Free)),
            Match = (w, c, v) => w.Belongings?.Bags(c, v) == true,
            Gap = c => Belongings.Pick(c.Option, Belongings.BagKeys) == Belongings.Item && Belongings.Items(c).Count == 0 ? "item" : NeedsValue(c, "number"),
            Chip = c => Belongings.Pick(c.Option, Belongings.BagKeys) switch
            {
                Belongings.Money => $"Gil: {NumberRule.Say(c.Value)}",
                Belongings.Item => $"{(Blank(c.Extra) ? "Item" : SavedLists.NameOf(c, ListField.Extra) is { Length: > 0 } list ? list : ValueList.Say(c.Extra, c.All, Eval.ItemLabel))}: {NumberRule.Say(c.Value)}",
                _ => $"Free Bag Slots: {NumberRule.Say(c.Value)}",
            },
            Now = (w, c) => w.Belongings is not { } have ? "your bags aren't loaded yet" : Belongings.Pick(c.Option, Belongings.BagKeys) switch
            {
                Belongings.Money => $"{have.Gil:N0} gil",
                Belongings.Item when Belongings.Items(c) is { Count: > 0 } items => Clip(string.Join(", ", items.Select(i => $"{have.Count(i)} {Eval.ItemLabel(i.ToString())}"))),
                _ => $"{have.FreeSlots} free",
            },
        },
        CardInfo.When(CardType.Gear, "Gear", "Worn down, or ready for materia", Group) with
        {
            Find = "repair durability condition spiritbond extract broken equipment",
            Start = c => (c.Option, c.Value) = (Belongings.Durability, Belongings.Usual(Belongings.Durability)),
            Match = (w, c, v) => w.Belongings?.Gear(c, v) == true,
            Gap = c => NeedsValue(c, "number"),
            Chip = c => Belongings.Pick(c.Option, Belongings.GearKeys) == Belongings.Bond ? $"Full Spiritbond: {NumberRule.Say(c.Value)}" : $"Durability: {NumberRule.Say(c.Value).Replace(" or", "% or")}",
            Now = (w, _) => w.Belongings is not { } have ? "your gear isn't loaded yet"
                : $"lowest durability {have.LowestDurability}%{(have.MostWorn.Length > 0 ? $" ({have.MostWorn})" : string.Empty)}, {have.Bonded} at full spiritbond",
        },
        CardInfo.When(CardType.Character, "Character", "The character you're logged in as", Group) with
        {
            Match = (w, _, v) => Eval.Character(w, v),
            Chip = c => Listed("Character", c, "name"),
            Now = (w, _) => w.CharacterKey,
            Yours = c => Blank(c.Value) ? null : "character",
        },
        CardInfo.When(CardType.Saved, "Saved Value", "What a Set Value card remembered", Group) with
        {
            Find = "something variable",
            BlankOk = true,
            // A value can carry what another flow reacted to, so the same limit on combat actions applies.
            Reactive = true,
            Match = (w, c, v) => w.SavedText(c.Option) is { Length: > 0 } saved && (v.Length == 0 || PluginValue.Matches(saved, Tokens.Fill(v, w))),
            Gap = c => SavedValues.Clean(c.Option).Length == 0 ? "name" : null,
            Chip = c => $"Saved {Or(SavedValues.Clean(c.Option), "value")} {Or(c.Value, "is set")}",
            Now = (w, c) => w.SavedText(c.Option) is { Length: > 0 } saved ? Clip(saved) : "nothing saved",
            Typed = TypedText.Value | TypedText.Option,
        },
        CardInfo.When(CardType.MoodleOn, "Moodle On", "A Moodle you have on", Group) with
        {
            Find = "moodles plugin",
            BlankOk = true,
            Match = (w, c, v) => w.Moodles is { } on && Moodles.On(on, c.Extra, Tokens.Fill(v, w)),
            Chip = c => $"Moodle {Or(c.Value, "any")}",
            Now = (w, _) => w.Moodles is not { } on ? "Moodles is not answering" : on.Count == 0 ? "none on" : Clip(string.Join(", ", on.Select(m => m.Title))),
            Needs = _ => "Moodles",
            Yours = c => Blank(c.Value) && Blank(c.Extra) || PublishForm.IsOnlyTokens(c.Value) ? null : "Moodle",
        },
        CardInfo.When(CardType.Mount, "Mount", "Any mount, or a mount name", Group) with
        {
            Start = c => c.Value = "any",
            BlankOk = true,
            Match = (w, _, v) => Eval.Mount(w, v),
            Chip = c => Listed("Mount", c, "any"),
            Now = (w, _) => w.Has("Mounted") ? (w.Mount.Length > 0 ? w.Mount : "mounted") : "not mounted",
        },
        CardInfo.When(CardType.MinionOut, "Minion", "Any minion out, or one by name", Group) with
        {
            Start = c => c.Value = "any",
            BlankOk = true,
            Match = (w, _, v) => v.Length == 0 || v.Equals("any", System.StringComparison.OrdinalIgnoreCase) ? w.Minion.Length > 0
                : v.Equals("none", System.StringComparison.OrdinalIgnoreCase) ? w.Minion.Length == 0 : w.Minion.Length > 0 && Match.AnyOf(w.Minion, v),
            Chip = c => Listed("Minion", c, "any"),
            Now = (w, _) => w.Minion.Length > 0 ? w.Minion : "no minion out",
        },
        CardInfo.When(CardType.Status, "Online Status", "The status shown on your name", Group) with
        {
            Gap = c => NeedsValue(c, "status"),
            Match = (w, _, v) => Eval.Status(w, v),
            Chip = c => Listed("Status", c, "name"),
            Now = (w, _) => w.OnlineStatus,
        },
        CardInfo.When(CardType.Target, "Target", "None, any, player, NPC, or a name", Group) with
        {
            Start = c => c.Value = "any",
            Match = (w, c, v) => Eval.Target(w, v) && (Blank(c.Extra) || Match.AnyOf(w.TargetName, c.Extra)),
            About = (w, _) => w.People.Find(p => p.IsTarget)?.Key,
            Chip = c => "Target " + (Names(c) is not { Length: > 0 } names ? Or(c.Value, "any") : Or(c.Value, "any") == "any" ? names : $"{c.Value.Trim()}: {names}"),
            Now = (w, _) => w.Target == "none" ? "no target" : $"{w.Target}: {w.TargetName}" + (w.TargetJob.Length > 0 ? $" ({w.TargetJob})" : string.Empty),
            Typed = TypedText.Names,
        },
    ];
}
