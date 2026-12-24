using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace Starflow;

// Something you own and bring out one of: minions, mounts, fashion accessories. One file for each beside this one.
// Bringing one out works like a switch in the game, so what is out is always looked at first.
internal abstract class OwnedThing
{
    public static readonly Minions Minions = new();
    public static readonly Mounts Mounts = new();
    public static readonly Accessories Accessories = new();
    public static readonly OwnedThing[] All = [Minions, Mounts, Accessories];

    // The Do card for it, its slot, and its name in a sentence.
    public abstract string CardType { get; }
    public abstract string Slot { get; }
    public abstract string What { get; }
    protected abstract ActionType Kind { get; }

    // Every one in the game, and whether you have it.
    protected abstract IEnumerable<(uint Id, string Name)> Read();
    protected abstract bool Have(uint id);
    // The one you have out, or 0.
    public abstract uint Out();

    // The game swaps it for the next one by itself.
    protected virtual bool SwapsAtOnce => false;
    // Put back only while it is still how the flow left it. Yours to change in between.
    protected virtual bool OnlyUntouched => true;
    protected virtual int AwayTries => 1;
    protected virtual bool PutAway(uint now, int attempt) => Use(Kind, now);
    // Why it has to stay as it is right now, or null.
    protected virtual string? Stays() => null;

    private List<(uint Id, string Name)>? names;
    private OwnedSwap? swap;
    private uint? left;

    private List<(uint Id, string Name)> Every() => names ??= Read().Where(r => r.Id > 0 && r.Name.Length > 0).ToList();

    public List<(uint Id, string Name)> Owned() => Plugin.ObjectTable.LocalPlayer is null ? [] : Every().FindAll(m => Have(m.Id));

    public IReadOnlyList<string> OwnedNames() => Owned().Select(m => m.Name).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    public string Name(uint id) => id == 0 ? string.Empty : Every().Find(m => m.Id == id).Name ?? $"#{id}";

    // The original is the one that was out before, for putting it back.
    public ActResult Run(Card card)
    {
        var now = Out();
        uint goal = 0;
        if (card.Option != OwnedPick.Dismiss)
        {
            if (OwnedPick.Choose(Owned(), card, now, What, Random.Shared.Next, out var none) is not { } pick) return new ActResult(false, none);
            goal = pick.Id;
        }
        if (!Change(now, goal, out var error)) return new ActResult(false, error);
        var detail = goal == now ? now == 0 ? $"No {What} was out" : $"{Name(goal)} was already out" : goal == 0 ? $"Put {Name(now)} away" : $"Brought out {Name(goal)}";
        return new ActResult(true, detail, Slot, now.ToString(CultureInfo.InvariantCulture), Look: goal == now ? null : () => Wrong(goal));
    }

    public bool PutBack(string original, out string error)
    {
        error = string.Empty;
        var now = Out();
        // Halfway through a change, what is out is still the flow's doing. The rest of the change is dropped.
        var halfway = swap is not null;
        swap = null;
        if (!uint.TryParse(original, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == now) return true;
        return (OnlyUntouched && !halfway && left != now) || Change(now, id, out error);
    }

    private bool Change(uint now, uint goal, out string error)
    {
        error = string.Empty;
        swap = null;
        left = goal;
        if (now == goal) return true;
        if (now != 0 && Stays() is { } why)
        {
            error = why;
            return false;
        }
        if (goal != 0 && (now == 0 || SwapsAtOnce))
        {
            if (Ready(Kind, goal) && Use(Kind, goal)) return true;
            error = $"The game does not allow a {What} here or right now.";
            return false;
        }
        swap = new OwnedSwap(goal, Plugin.Instance.Engine.Clock, AwayTries);
        return true;
    }

    private string? Wrong(uint goal) => left != goal || Out() == goal || swap is not null ? null
        : goal == 0 ? $"Your {What} is still out." : $"{Name(goal)} did not come out. Moving, a fight, or being indoors can stop it.";

    // Every frame, for the ones that take two steps.
    public static void Tick()
    {
        foreach (var thing in All) thing.Next();
    }

    public static void Drop()
    {
        foreach (var thing in All) (thing.swap, thing.left) = (null, null);
    }

    private void Next()
    {
        if (swap is null) return;
        if (Plugin.ObjectTable.LocalPlayer is null || Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.InCombat])
        {
            swap = null;
            return;
        }
        var now = Out();
        var goal = swap.Goal;
        switch (swap.Step(now, goal != 0 && !Plugin.Condition[ConditionFlag.Casting] && Ready(Kind, goal), Plugin.Instance.Engine.Clock))
        {
            case OwnedSwap.Next.PutAway: PutAway(now, swap.Tries); break;
            case OwnedSwap.Next.BringOut: Use(Kind, goal); swap = null; break;
            case OwnedSwap.Next.Done or OwnedSwap.Next.GaveUp: swap = null; break;
        }
    }

    // ---------- the game ----------

    protected static unsafe GameCharacter* Me() => (GameCharacter*)(Plugin.ObjectTable.LocalPlayer?.Address ?? IntPtr.Zero);

    protected static string Title(string name) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name);

    private static unsafe bool Ready(ActionType kind, uint id) => ActionManager.Instance() is var actions && actions is not null && actions->GetActionStatus(kind, id) == 0;

    protected static unsafe bool Use(ActionType kind, uint id) => ActionManager.Instance() is var actions && actions is not null && actions->UseAction(kind, id);
}
