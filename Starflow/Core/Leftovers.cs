using System;
using System.Collections.Generic;

namespace Starflow;

// Something a flow changed and still has to put back, kept on disk. If you log out or the game closes first, it goes
// back at your next login.
[Serializable]
public sealed class Leftover
{
    // First Last@World, or blank for things that belong to this PC.
    public string Who { get; set; } = string.Empty;
    public string Slot { get; set; } = string.Empty;
    public string Original { get; set; } = string.Empty;
    // What the flow made of it. Anything else by then is your own change, and stays.
    public string Ours { get; set; } = string.Empty;
    public string FlowId { get; set; } = string.Empty;
    public string Flow { get; set; } = string.Empty;
}

// No Dalamud types, so it can be tested.
public static class Leftovers
{
    // What the engine keeps the old search comment and the old Penumbra collection under.
    public const string Comment = "comment";
    public const string ModCollection = "mods-in-use";

    private static readonly string[] OnThisPc = ["plugin:", "collection:", "flow:", "folder:"];

    public static bool Mine(Leftover left, string who) => left.Who.Length == 0 || left.Who.Equals(who, StringComparison.OrdinalIgnoreCase);

    public static Leftover? Find(List<Leftover> all, string who, string slot) => all.Find(l => l.Slot == slot && Mine(l, who));

    public static void Note(List<Leftover> all, string who, string slot, string original, string ours, FlowItem flow)
    {
        Drop(all, who, slot);
        all.Add(new Leftover
        {
            Who = Array.Exists(OnThisPc, p => slot.StartsWith(p, StringComparison.Ordinal)) ? string.Empty : who,
            Slot = slot, Original = original, Ours = ours, FlowId = flow.Id, Flow = flow.Name,
        });
    }

    public static bool Drop(List<Leftover> all, string who, string slot) => all.RemoveAll(l => l.Slot == slot && Mine(l, who)) > 0;

    // An original in the same words as what the slot says now. Plugins and collections keep more behind a |.
    public static string Plain(string slot, string original) =>
        slot.StartsWith("plugin:", StringComparison.Ordinal) || slot.StartsWith("collection:", StringComparison.Ordinal) ? original.Split('|')[0] : original;
}
