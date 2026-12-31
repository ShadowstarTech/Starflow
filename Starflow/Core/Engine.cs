using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

internal sealed record Confirm(string FlowId, string FlowName, Card Card, TimeSpan Until);

internal sealed class Engine
{
    // A When that blinks false for less than this keeps its ask. Zone lines do that.
    private static readonly TimeSpan AskGrace = TimeSpan.FromSeconds(4);
    // How long a prompt about another player waits before it goes away by itself.
    private static readonly TimeSpan AskFor = TimeSpan.FromMinutes(5);
    // How long something to do to another player waits for a fight to end.
    private static readonly TimeSpan FightFor = TimeSpan.FromMinutes(10);

    private sealed class Kept
    {
        public required FlowItem Flow;
        public required Card Card;
        public required TimeSpan At;
        public TimeSpan? Due;
        public Run? Run;
    }

    // Gear sets to put back once a fight is over, and whose they are.
    private readonly Dictionary<string, (FlowItem Flow, string Original)> owed = [];

    // What came up during a fight. Player actions have the player already settled.
    private readonly List<Kept> afterFight = [];
    // The player each flow is about, by flow. See Subject.
    private readonly Dictionary<string, string> about = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> said = new(StringComparer.Ordinal);

    // What can be put back without a character logged in.
    private static readonly string[] Local = ["setting:", "penumbra:", "plugin:", "collection:", "yesalready", "pandora:", "orchestrion", "customize:", "call:", "title", BardSpots.Slot, PlateCards.Slot];

    private readonly Configuration config;
    private readonly Dictionary<string, TimeSpan> trueSince = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TimeSpan> askLost = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TimeSpan> falseSince = new(StringComparer.Ordinal);
    // When each flow last started or asked, for its cooldown.
    private readonly Dictionary<string, TimeSpan> lastStart = new(StringComparer.Ordinal);
    // Random picks: what each group picked last, and by flow, the Do cards that sat out this time.
    private readonly Dictionary<string, string> picked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> sittingOut = new(StringComparer.Ordinal);
    private readonly Chances chances = new();
    private readonly Steps steps = new();
    private readonly HashSet<string> active = new(StringComparer.Ordinal);
    private readonly HashSet<string> held = new(StringComparer.Ordinal);
    private readonly HashSet<string> accepted = new(StringComparer.Ordinal);
    private readonly List<string> pending = [];
    private readonly List<Confirm> confirms = [];
    private readonly Dictionary<string, Slot> slots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> errors = new(StringComparer.Ordinal);
    private readonly List<Run> runs = [];
    // Things to look at again a few seconds after a card ran, such as whether a plugin really switched off.
    private readonly List<(TimeSpan Due, FlowItem Flow, Card Card, Func<string?> Look)> later = [];
    // Savestates being watched, by card.
    private readonly Dictionary<string, MoodleKeep> keeps = new(StringComparer.Ordinal);
    // Who switched a flow or folder off, for the log. By slot.
    private readonly Dictionary<string, string> switchedBy = new(StringComparer.Ordinal);
    private readonly FlipGuard flips = new();
    // Flows and cards you are trying out, and until when.
    public const int TryFor = 60;
    private readonly Dictionary<string, TimeSpan> trying = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TimeSpan> pretending = new(StringComparer.Ordinal);
    private bool unsaved;
    // When this character came in, and whether what an earlier session left behind has been looked at since.
    public const int TidyAfter = 10;
    private TimeSpan? cameIn;
    private bool tidied;
    private TimeSpan nextSave;
    private TimeSpan nextPoll;
    private TimeSpan lastPump;
    // The last look found neither a character nor the title screen.
    private bool loading;

    public Engine(Configuration config) => this.config = config;

    // Gives 0 to n - 1. The tests load it.
    public Func<int, int> Dice { get; set; } = Random.Shared.Next;

    // Framework time. Only moves forward, so a wall clock change cannot fire a stack twice.
    public TimeSpan Clock { get; private set; }
    public World Last { get; private set; } = new();
    public IReadOnlyList<string> Pending => pending;
    public IReadOnlyList<Confirm> Confirms => confirms;
    public ActivityLog Log { get; } = new();
    public int AskSerial { get; private set; }
    public int Waiting => pending.Count + confirms.Count + Questions.Count;

    public bool IsActive(string id) => active.Contains(id);
    // Seconds left of trying a flow out, or 0.
    public double TryLeft(string id) => Left(trying, id);
    public double PretendLeft(string cardId) => Left(pretending, cardId);

    private double Left(Dictionary<string, TimeSpan> list, string id) => list.TryGetValue(id, out var until) && until > Clock ? (until - Clock).TotalSeconds : 0;

    // Runs a flow for a minute as if its When were true, on or off, and then stops it the usual way.
    public void Try(FlowItem flow)
    {
        if (Catalog.Missing(flow).Count > 0) return;
        trying[flow.Id] = Clock + TimeSpan.FromSeconds(TryFor);
        held.Remove(flow.Id);
        Log.Add(flow, Did.Started, "Try It, by you");
        Tick(true);
    }

    // Counts one When or Until card as true for a minute. Asking again ends it.
    public void Pretend(Card card)
    {
        var on = PretendLeft(card.Id) > 0;
        pretending.Remove(card.Id);
        if (!on) pretending[card.Id] = Clock + TimeSpan.FromSeconds(TryFor);
    }

    // The switched-off folder this flow is in, or null.
    public string? RestsIn(FlowItem flow) => FlowSwitch.RestsIn(config.FoldersOff, flow.FolderKey);
    public bool IsOn(FlowItem flow) => flow.Enabled && RestsIn(flow) is null;
    public bool IsHeld(string id) => held.Contains(id);
    // Seconds until a flow that is on stops, while When is false and Hold to Stop is counting. Null when it is not.
    public double? StopsIn(FlowItem flow) => active.Contains(flow.Id) && falseSince.TryGetValue(flow.Id, out var since)
        ? Math.Max(0, flow.LingerSec - (Clock - since).TotalSeconds) : null;
    public bool IsRunning(string id) => runs.Exists(r => r.FlowId == id);
    public string? Error(string cardId) => errors.TryGetValue(cardId, out var e) ? e : null;

    // A window is open that shows what the game says right now.
    public Func<bool> Watched { get; set; } = () => false;
    // Called when the checks start again after a rest.
    public Action? Waking { get; set; }
    // Nothing is on and nothing is being looked at, so the game isn't read at all.
    public bool Resting { get; private set; }
    public bool Trying => trying.Count > 0;
    // How long one check takes, evened out over the last ones, and how many there have been.
    public double CheckMs { get; private set; }
    public FlowCosts Costs { get; } = new();
    public long Checks { get; private set; }

    private bool Needed() =>
        active.Count + runs.Count + slots.Count + owed.Count + afterFight.Count + trying.Count + pending.Count + confirms.Count + later.Count > 0
        || (!tidied && config.Leftovers.Count > 0) || (config.Enabled && config.Flows.Exists(IsOn)) || Watched();

    // The game as it is now, also when the regular check is resting.
    private void Look()
    {
        if (!Last.LoggedIn || Resting) Last = Snapshot();
    }

    public void Advance(TimeSpan delta)
    {
        if (delta > TimeSpan.Zero) Clock += delta;
    }

    // A loading screen can leave you without a character for a moment. Nothing runs, and the waits keep their length.
    public void Hold()
    {
        var dt = Clock - lastPump;
        lastPump = Clock;
        foreach (var run in runs)
            for (var i = run.Cursor; i < run.Items.Count; i++) run.Items[i].Due += dt;
    }

    // Logout or plugin unload. The queue is dropped on purpose: a half-fired macro does not resume.
    // Here: Starflow is closing, but your character is still in, so everything can go back.
    public void Reset(bool here = false)
    {
        SaveValues(true);
        keeps.Clear();
        (cameIn, tidied) = (null, false);
        if (active.Count + trying.Count + pretending.Count + owed.Count + afterFight.Count == 0 && runs.Count == 0 && slots.Count == 0 && pending.Count == 0 && confirms.Count == 0)
        {
            Last = new World();
            return;
        }

        var dropped = runs.Sum(r => r.Items.Count - r.Cursor);
        foreach (var (key, slot) in slots)
        {
            var owner = config.Flows.Find(f => f.Id == slot.OwnerId);
            if (owner is null) continue;
            if (owner.OnStop == StopMode.Keep || slot.Keep || slot.Overridden)
            {
                Forget(key);
                continue;
            }
            // These are on this PC and can be put back here. Status and glamour need a character.
            if (!here && !FlowSwitch.IsSlot(key) && !Local.Any(l => key.StartsWith(l, StringComparison.Ordinal))) continue;
            if (PutBack(key, slot.Original, out var error))
            {
                Forget(key);
                Log.Add(owner, Did.PutBack, SlotName(key) + ", as you logged out or Starflow closed");
            }
            else Plugin.Log.Warning("Restore of {Key} on logout or unload failed: {Error}", key, error);
        }

        if (dropped > 0 || active.Count > 0)
            Plugin.Log.Information("Logged out or unloaded. {Count} queued cards dropped; they will not resume.", dropped);

        foreach (var flow in config.Flows.Where(f => active.Contains(f.Id))) Log.Add(flow, Did.Stopped, "logged out or unloaded");
        later.Clear();
        afterFight.Clear();
        owed.Clear();
        about.Clear();
        said.Clear();
        active.Clear();
        held.Clear();
        accepted.Clear();
        pending.Clear();
        askLost.Clear();
        confirms.Clear();
        runs.Clear();
        slots.Clear();
        trueSince.Clear();
        falseSince.Clear();
        sittingOut.Clear();
        switchedBy.Clear();
        trying.Clear();
        pretending.Clear();
        flips.Clear();
        chances.Clear();
        steps.Clear();
        Last = new World();
        SaveValues(true);
    }

    // A snapshot that knows how the Chance cards rolled.
    private World Snapshot()
    {
        var world = World.Capture();
        world.Rolled = chances.Hit;
        world.StepOf = steps.Of;
        world.Stepped = steps.Holds;
        world.FlowState = StateOf;
        world.Pretend = c => pretending.Count > 0 && PretendLeft(c.Id) > 0;
        return world;
    }

    public void Tick(bool force)
    {
        if (!force && Clock < nextPoll)
        {
            if (loading) Hold();
            else Pump(true);
            return;
        }
        nextPoll = Clock + TimeSpan.FromSeconds(Math.Max(0.15f, config.PollSec));
        if (!force && !Needed())
        {
            Resting = true;
            lastPump = Clock;
            return;
        }
        if (Resting) Waking?.Invoke();
        Resting = false;
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        Check();
        var took = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        Stalls.Add("One Check", took);
        CheckMs = Checks++ == 0 ? took : CheckMs * 0.9 + took * 0.1;
    }

    // Which flows were ticked on at the last check, for folders with one at a time.
    private readonly HashSet<string> wereOn = new(StringComparer.Ordinal);

    private void Check()
    {
        var began = Stalls.Begin();
        var now = Snapshot();
        Stalls.End(began, "Reading the Game");
        loading = !now.Known;
        if (loading)
        {
            Hold();
            return;
        }
        if (Last.LoggedIn && !now.LoggedIn) Reset();
        Last = now;

        if (Scenes.Settle(config.Flows, config.FoldersOne, wereOn)) config.Save();
        if (!config.Enabled)
        {
            foreach (var flow in Ordered().Where(f => active.Contains(f.Id)).ToList()) Stop(flow, true, false, "Starflow was turned off");
            Pump(false);
            return;
        }

        Pump(true);

        // Mid zone line the snapshot is not trustworthy. Nothing starts or stops on it.
        if (Last.LoggedIn && (Last.Has("BetweenAreas") || Last.TerritoryId == 0)) return;

        FlowItem? before = null;
        var since = 0L;
        foreach (var flow in Ordered().ToList())
        {
            Timed();
            (before, since) = (flow, Stalls.Begin());
            if (Quiet(flow)) continue;

            // Most flows are off most of the time, and those need no closer look.
            if (!IsOn(flow) && !active.Contains(flow.Id) && !trying.ContainsKey(flow.Id))
            {
                pending.Remove(flow.Id);
                held.Remove(flow.Id);
                chances.Forget(flow);
                steps.Forget(flow);
                Costs.Forget(flow.Id);
                before = null;
                continue;
            }

            var gaps = Catalog.Missing(flow);
            var sitsOut = !Last.LoggedIn && !LoggedOut.Waits(flow);
            var tried = TryLeft(flow.Id) > 0;
            var ended = !tried && trying.Remove(flow.Id);
            var on = tried || IsOn(flow);
            if (!on || gaps.Count > 0 || sitsOut)
            {
                if (active.Contains(flow.Id)) Stop(flow, true, false, ended ? "the try is over" : !on ? WhyOff(flow) : gaps.Count > 0 ? gaps[0] : "no character is in");
                pending.Remove(flow.Id);
                // Switching it on again is a fresh start.
                if (!on) held.Remove(flow.Id);
                chances.Forget(flow);
                continue;
            }

            var when = tried || (flow.Active(Section.When).Count > 0 && WhenHolds(flow));
            if (when) falseSince.Remove(flow.Id);
            else if (flow.LingerSec > 0 && active.Contains(flow.Id))
            {
                if (!falseSince.TryGetValue(flow.Id, out var gone)) falseSince[flow.Id] = gone = Clock;
                when = (Clock - gone).TotalSeconds < flow.LingerSec;
            }
            if (!when)
            {
                falseSince.Remove(flow.Id);
                trueSince.Remove(flow.Id);
                held.Remove(flow.Id);
                accepted.Remove(flow.Id);
                if (pending.Contains(flow.Id))
                {
                    if (!askLost.TryGetValue(flow.Id, out var lost)) askLost[flow.Id] = Clock;
                    else if (Clock - lost >= AskGrace)
                    {
                        pending.Remove(flow.Id);
                        askLost.Remove(flow.Id);
                    }
                }
                if (active.Contains(flow.Id)) Stop(flow, true, false, "no longer true: " + Eval.Because(flow, Section.When, Last, false));
                continue;
            }

            askLost.Remove(flow.Id);
            if (!trueSince.ContainsKey(flow.Id)) trueSince[flow.Id] = Clock;
            var ready = tried || flow.HoldSec <= 0 || (Clock - trueSince[flow.Id]).TotalSeconds >= flow.HoldSec;
            if (!ready) continue;

            if (active.Contains(flow.Id))
            {
                chances.Look(flow, Section.Until, Last, Clock, false, Dice);
                steps.Look(flow, Section.Until, Last, Clock);
                if (flow.Active(Section.Until).Count > 0 && Eval.SectionMatches(flow, Section.Until, Last))
                {
                    // Until is a rising end. The flow stays off until When itself goes false.
                    held.Add(flow.Id);
                    trying.Remove(flow.Id);
                    Stop(flow, true, false, "Until: " + Eval.Because(flow, Section.Until, Last, true));
                }
                continue;
            }

            if (held.Contains(flow.Id)) continue;

            if (flow.Mode == RunMode.Ask && !tried)
            {
                if (accepted.Contains(flow.Id)) Start(flow, true);
                else if (!pending.Contains(flow.Id) && CooldownLeft(flow) <= 0)
                {
                    pending.Add(flow.Id);
                    Note(flow);
                    lastStart[flow.Id] = Clock;
                    AskSerial++;
                    Log.Add(flow, Did.Asked, "waiting for a yes in Prompts");
                }
                continue;
            }

            if (tried || CooldownLeft(flow) <= 0) Start(flow, true);
        }
        Timed();
        confirms.RemoveAll(c => c.Until < Clock);
        Upkeep();

        void Timed()
        {
            if (before is not null) Costs.Add(before.Id, System.Diagnostics.Stopwatch.GetElapsedTime(since).TotalMilliseconds);
            before = null;
        }
    }

    // A flow that is on keeps a little more room at the edge of a distance, so standing on the line does not flicker it.
    private bool WhenHolds(FlowItem flow)
    {
        Last.Loose = active.Contains(flow.Id);
        try
        {
            chances.Look(flow, Section.When, Last, Clock, Last.Loose && flow.LingerSec > 0, Dice);
            steps.Look(flow, Section.When, Last, Clock);
            return Eval.SectionMatches(flow, Section.When, Last);
        }
        finally
        {
            Last.Loose = false;
        }
    }

    private double CooldownLeft(FlowItem flow) =>
        flow.CooldownSec > 0 && lastStart.TryGetValue(flow.Id, out var at) ? flow.CooldownSec - (Clock - at).TotalSeconds : 0;

    private bool SitsOut(FlowItem flow, Card card) => sittingOut.TryGetValue(flow.Id, out var cards) && cards.Contains(card.Id);

    // Its turn in the list hasn't come yet, such as behind a question. Going around again, it had its turn.
    private bool StillAhead(FlowItem flow, Card card) => runs.Exists(r => r.FlowId == flow.Id && r.Phase == Section.Do && r.Round == 0 && r.Items.FindIndex(r.Cursor, w => w.Card.Id == card.Id) >= 0);

    // These cards of the list don't run this time, so nothing keeps them up either.
    private void SitOut(FlowItem flow, Run run, int from, int to)
    {
        if (run.Phase != Section.Do || !sittingOut.TryGetValue(flow.Id, out var cards)) return;
        for (var i = from; i < to; i++) cards.Add(run.Items[i].Card.Id);
    }

    // Cards that keep working while their flow is on: values that follow the game, and the Moodles savestate.
    private void Upkeep()
    {
        var watched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var flow in config.Flows.Where(f => active.Contains(f.Id)))
        {
            foreach (var card in flow.Active(Section.Do).Where(c => !SitsOut(flow, c) && !StillAhead(flow, c)))
            {
                if (card.Type == CardType.SaveValue && card.Permanent) unsaved |= Actions.Follow(card, Last, flow.Name);
                else if (card.Type == CardType.DoorCount) Actions.CountDoor(card, Last);
                else if (card.Type == CardType.MoodleKeep && watched.Add(card.Id)) KeepMoodles(flow, card, !Quiet(flow));
                else if (card.Type is CardType.Title or CardType.MoodleMade or CardType.PlateLine or CardType.PlateMark && Holds(flow, card)) KeepWords(flow, card);
            }
        }
        foreach (var id in keeps.Keys.Where(k => !watched.Contains(k)).ToList()) keeps.Remove(id);
        Tidy();
        SaveValues(false);
    }

    // Whether what this card set is what is there now: no other flow, and no later card in this one, has set it since.
    private bool Holds(FlowItem flow, Card card) =>
        SlotKey(card) is { } key && slots.TryGetValue(key, out var slot) && slot.OwnerId == flow.Id && slot.CardId == card.Id;

    private void KeepWords(FlowItem flow, Card card)
    {
        Recall(flow.Id);
        try { Actions.KeepUp(RandomPick.Current(card, picked, Dice), Last); }
        finally { Recall(null); }
    }

    private void KeepMoodles(FlowItem flow, Card card, bool mayAct)
    {
        if (!keeps.TryGetValue(card.Id, out var keep)) keeps[card.Id] = keep = new MoodleKeep();
        var group = Moodles.Group(card.Extra);
        var on = Last.Moodles is { } mine ? group.Where(g => mine.Any(m => m.Id == g.Id)).ToList() : null;
        var saved = SavedValues.Find(config.Saved, card.Value, Last.CharacterKey);
        // Another card may have set a plain value under the same name. Only a savestate's own ids count.
        var ids = saved is { Data.Length: > 0 } ? saved.Data.Split(',').Where(id => group.Any(g => g.Id == id)).ToList() : null;
        switch (keep.Step(on?.ConvertAll(g => g.Id), ids, GameWatch.Moments.LastArrival, DateTime.UtcNow, mayAct))
        {
            case MoodleKeep.Next.Save:
                // A dash stands for none on, so it is not mistaken for nothing saved.
                unsaved |= SavedValues.Set(config.Saved, card.Value, string.Join(", ", on!.Select(g => g.Name)), Last.CharacterKey, flow.Name, DateTime.UtcNow,
                    on!.Count == 0 ? "-" : string.Join(',', on.Select(g => g.Id)));
                break;
            case MoodleKeep.Next.Restore:
                if (Bridges.SwapMoodles(group.ConvertAll(g => g.Id), ids!, out var error))
                {
                    errors.Remove(card.Id);
                    Log.Add(flow, Did.PutBack, "Moodles: " + (saved!.Value.Length > 0 ? saved.Value : "none on"));
                }
                else
                {
                    errors[card.Id] = error;
                    Log.Add(flow, Did.Failed, $"{card.Title}: {error}");
                }
                break;
            case MoodleKeep.Next.GaveUp:
                errors[card.Id] = "Moodles did not keep what was put back. What was remembered is still saved.";
                Log.Add(flow, Did.Failed, $"{card.Title}: {errors[card.Id]}");
                break;
        }
    }

    // Values can change on every check, so they are written every 10 seconds, and at logout and unload.
    private void SaveValues(bool now)
    {
        if (!unsaved || (!now && Clock < nextSave)) return;
        unsaved = false;
        nextSave = Clock + TimeSpan.FromSeconds(10);
        config.Save();
    }

    // ---------- what an earlier session left behind ----------

    private void Forget(string key) => unsaved |= Leftovers.Drop(config.Leftovers, Last.CharacterKey, key);

    // What a slot says now, or null when it can't be read, or can't outlast a logout.
    private string? Now(string key) => FlowSwitch.IsSlot(key)
        ? FlowSwitch.FolderOf(key) is { } folder ? OnOff(FlowSwitch.FolderOn(config.FoldersOff, folder))
            : config.Flows.Find(f => FlowSwitch.Slot(f.Id) == key) is { } flow ? OnOff(flow.Enabled) : null
        : Actions.Now(key, Last);

    private static string OnOff(bool on) => on ? "on" : "off";

    // Written down until it is put back, so it survives a logout or a crash.
    private void Remember(FlowItem flow, bool keep, string key, string original, string? ours)
    {
        if (keep || flow.OnStop == StopMode.Keep || original.Length == 0 || (ours ?? Now(key)) is not { } set)
        {
            Forget(key);
            return;
        }
        Leftovers.Note(config.Leftovers, Last.CharacterKey, key, original, set, flow);
        unsaved = true;
    }

    // Flows get a moment to start again first, since those take over what they left.
    private void Tidy()
    {
        if (tidied || !Last.LoggedIn || Last.CharacterKey.Length == 0) return;
        cameIn ??= Clock;
        if ((Clock - cameIn.Value).TotalSeconds < TidyAfter || Last.Has("InCombat")) return;
        tidied = true;
        foreach (var left in config.Leftovers.FindAll(l => Leftovers.Mine(l, Last.CharacterKey) && !slots.ContainsKey(l.Slot) && !owed.ContainsKey(l.Slot)))
        {
            // Not read yet. It gets another chance next time.
            if (Now(left.Slot) is not { } now) continue;
            config.Leftovers.Remove(left);
            unsaved = true;
            if (now != left.Ours) continue;
            var flow = config.Flows.Find(f => f.Id == left.FlowId) ?? new FlowItem { Id = left.FlowId, Name = left.Flow };
            if (PutBack(left.Slot, left.Original, out var error)) Log.Add(flow, Did.PutBack, SlotName(left.Slot) + ", left from last time");
            else Log.Add(flow, Did.Failed, $"could not put back {SlotName(left.Slot)}, left from last time: {error}");
        }
    }

    public void Accept(string id)
    {
        pending.Remove(id);
        askLost.Remove(id);
        accepted.Add(id);
        held.Remove(id);
        Tick(true);
    }

    public void Decline(string id)
    {
        pending.Remove(id);
        askLost.Remove(id);
        held.Add(id);
        if (config.Flows.Find(f => f.Id == id) is not { } flow) return;
        Greeted(flow);
        Log.Add(flow, Did.Skipped, "you said no");
    }

    // Greet Once is done with the player this flow is about, and goes on to the next one.
    private void Greeted(FlowItem flow)
    {
        if (about.GetValueOrDefault(flow.Id) is not { Length: > 0 } who) return;
        foreach (var card in flow.Active(Section.When).Where(c => c.Type == CardType.GreetOnce)) VenueBook.Greeted.Mark(card.Id, who, Last.Now);
    }

    public void Answer(Confirm confirm, bool yes)
    {
        confirms.Remove(confirm);
        if (!yes)
        {
            errors[confirm.Card.Id] = "Declined.";
            Log.Add(DateTime.Now, confirm.FlowId, confirm.FlowName, Did.Skipped, $"{confirm.Card.Title}: you said no");
            return;
        }
        var result = Actions.Run(confirm.Card, Last, true);
        Log.Add(DateTime.Now, confirm.FlowId, confirm.FlowName, result.Ok ? Did.Ran : Did.Failed, $"{confirm.Card.Title}: {result.Detail}");
        if (result.Ok) errors.Remove(confirm.Card.Id);
        else errors[confirm.Card.Id] = result.Detail;
    }

    // One shot: Do runs once and nothing latches. Slotted cards are skipped unless the flow is already on,
    // so a one-shot never leaves an owner behind that is not active.
    public void RunOnce(FlowItem flow)
    {
        Look();
        var on = active.Contains(flow.Id);
        Log.Add(flow, Did.Started, "Run Once, by you");
        if (!on && (Subject.Of(flow, Last).Length > 0 || Subject.Said(flow, Last).Length > 0)) Note(flow);
        Enqueue(flow, Section.Do, false, on, !on);
    }

    public void Stop(FlowItem flow, bool quiet) => Stop(flow, quiet, true, "you stopped it");

    private void Stop(FlowItem flow, bool quiet, bool manual, string why)
    {
        var was = active.Remove(flow.Id);
        // The roll that ended it is not there to end it again the moment it starts.
        chances.Forget(flow, Section.Until);
        steps.Forget(flow, Section.Until);
        Log.Add(flow, Did.Stopped, why);
        trying.Remove(flow.Id);
        if (manual && Last.Known) held.Add(flow.Id);
        runs.RemoveAll(r => r.FlowId == flow.Id && r.Phase == Section.Do);
        // Something to do to another player waits for its answer even when what set it off is over.
        confirms.RemoveAll(c => c.FlowId == flow.Id && c.Card.Section == Section.Do && (manual || c.Card.Type != CardType.PlayerAction));
        if (manual) afterFight.RemoveAll(k => k.Flow.Id == flow.Id);
        if (flow.Active(Section.After).Count == 0) Release(flow);
        else Enqueue(flow, Section.After, true, true, false);
        if (!quiet && config.NotifyInChat) Plugin.Notify(was ? $"Stopped {flow.Name}" : $"Ran After for {flow.Name}");
    }

    // Why this flow is on, or why it is not. The first line is the answer; the card lines are the reasons.
    public IEnumerable<string> Why(FlowItem flow)
    {
        Look();
        var world = Last;
        yield return "Why: " + Verdict(flow, world);
        foreach (var line in Eval.Explain(flow, world)) yield return line;
    }

    private string Verdict(FlowItem flow, World world)
    {
        if (!world.LoggedIn && !LoggedOut.Waits(flow))
            return "no character is in. Only flows with a Logged Out, Title Screen, Character Select, or Character Creation state run then.";
        if (!config.Enabled) return "Starflow is turned off in the top bar.";
        if (Plugin.Instance is { IsPaused: true }) return "Starflow is paused. /fl resume";
        var missing = Catalog.Missing(flow);
        if (missing.Count > 0) return $"it is not ready to run: {missing[0]}.";
        if (TryLeft(flow.Id) is > 0 and var tryLeft) return $"you are trying it out, for {Timing.Say(Math.Ceiling(tryLeft))} more.";
        if (!flow.Enabled) return "this flow is switched off. Tick On to let it run.";
        if (RestsIn(flow) is { } folder) return $"its folder {folder} is switched off. Tick the folder in the list to let it run.";
        if (StopsIn(flow) is { } left0) return $"it is on, but When is false. It stops in {Timing.Say(Math.Ceiling(left0))} unless When comes true again.";
        if (active.Contains(flow.Id)) return "it is on. When matched, and Until has not tripped.";
        if (QuietRules.Holding(config, world, flow) is { } pause) return $"the {pause} pause in Settings is holding it right now.";
        if (flow.Active(Section.When).Count == 0) return flow.In(Section.When).Count == 0 ? "When is empty, so it does not start on its own." : "Every When card is off, so it does not start on its own.";
        if (!Eval.SectionMatches(flow, Section.When, world))
            return flow.WhenJoin == Join.All ? "When is false. Every When card must be true; the 'no' lines below are the ones stopping it." : "When is false. At least one When card must be true, and none are.";
        if (held.Contains(flow.Id)) return "it was stopped (by Until, Stop, or a skipped prompt) and waits for When to go false once before it can start again.";
        if (pending.Contains(flow.Id)) return "it is waiting for a yes in Prompts.";
        if (flow.HoldSec > 0 && trueSince.TryGetValue(flow.Id, out var since) && (Clock - since).TotalSeconds < flow.HoldSec)
            return $"When is true, but Hold to Start waits {Timing.Say(flow.HoldSec)} first.";
        if (CooldownLeft(flow) is > 0 and var left) return $"When is true, but its cooldown has {Timing.Say(Math.Ceiling(left))} to go.";
        return "When is true. It starts on the next check.";
    }

    // Both stages, labelled: Do when the flow starts, After and Revert when it stops. Nothing is sent.
    public IEnumerable<string> Dry(FlowItem flow)
    {
        yield return "Stage 1 · On start (Do)";
        foreach (var line in DryStage(flow, Section.Do)) yield return "  " + line;
        yield return "Stage 2 · On stop (After)";
        foreach (var line in DryStage(flow, Section.After)) yield return "  " + line;
        var slotted = flow.Active(Section.Do).Where(c => CardType.IsSlotted(c) && !c.Keep).ToList();
        yield return "Stage 3 · Revert";
        if (flow.OnStop == StopMode.Keep) yield return "  Stop is Keep. Nothing is put back.";
        else if (slotted.Count == 0) yield return "  Nothing in Do can be put back.";
        else foreach (var card in slotted) yield return "  put back what was there before: " + card.Label;
        yield return "Dry run. Nothing was sent.";
    }

    private IEnumerable<string> DryStage(FlowItem flow, Section section)
    {
        var at = 0;
        var i = 0;
        var world = Last;
        var active = flow.Active(section);
        foreach (var card in flow.In(section))
        {
            var key = Catalog.Key(section, i++);
            if (card.Off)
            {
                yield return $"{Stamp(at)}  {key}  off, skipped: {card.Described}";
                continue;
            }
            if (card.Type == CardType.Wait)
            {
                at += Timing.After(card);
                yield return $"{Stamp(at)}  {key}  wait {Timing.SayWait(card)}{(Timing.Varies(card) ? ", so the rest can be later" : string.Empty)}";
                continue;
            }

            if (card.Type == CardType.WaitUntil)
            {
                yield return $"{Stamp(at)}  {key}  {WaitUntil.Say(card)}. The rest can be later.";
                continue;
            }

            var times = Math.Clamp(card.Repeat <= 0 ? 1 : card.Repeat, 1, 30);
            var gap = Timing.After(card);
            (world.About, world.Said) = (AboutOf(flow), SaidOf(flow));
            var text = RandomPick.On(card) ? "one of: " + string.Join(" / ", RandomPick.Each(card).Select(Say)) : Say(card);
            (world.About, world.Said) = (string.Empty, []);
            var repeat = times > 1 ? $"  ×{times}, {Timing.SayMs(gap)} apart" : string.Empty;
            var slot = section != Section.Do || !CardType.IsSlotted(card) ? string.Empty
                : card.Keep || flow.OnStop == StopMode.Keep ? "  [slot, keep]" : "  [slot, reverts]";
            if (Picks.Group(card) is { Length: > 0 } group)
            {
                // Only one of the group runs, so none of them moves the clock on.
                yield return $"{Stamp(at)}  {key}  {text}{repeat}{slot}  [random pick {group}, {Picks.Odds(active, card)}]";
                continue;
            }
            yield return $"{Stamp(at)}  {key}  {text}{repeat}{slot}";
            if (card.Type == CardType.Command && times > 1) at += gap * (times - 1);
            if (gap > 0 && card.Type == CardType.Command) at += gap;
        }
        if (i == 0) yield return $"{section} is empty.";

        string Say(Card card) => card.Type switch
        {
            CardType.Command or CardType.Notice => Tokens.Fill(card.Value, world),
            CardType.SearchComment => ChatSender.Comment(Tokens.Fill(card.Value, world)),
            CardType.PartyFinder => $"{card.Label}: {PartyFinderText.Fit(Tokens.Fill(card.Value, world))}",
            CardType.SaveValue when SavedValues.How(card) == SaveHow.Text => $"{card.Label}, now \"{Tokens.Fill(card.Value, world)}\"",
            _ => card.Described,
        };
    }

    public IEnumerable<string> ActiveNames()
    {
        foreach (var flow in config.Flows)
        {
            if (active.Contains(flow.Id)) yield return flow.Name;
        }
    }

    // The flow is being deleted. Its After will not run, so whatever it owns is released now.
    public void Forget(FlowItem flow)
    {
        active.Remove(flow.Id);
        held.Remove(flow.Id);
        accepted.Remove(flow.Id);
        pending.Remove(flow.Id);
        trueSince.Remove(flow.Id);
        falseSince.Remove(flow.Id);
        lastStart.Remove(flow.Id);
        trying.Remove(flow.Id);
        sittingOut.Remove(flow.Id);
        askLost.Remove(flow.Id);
        about.Remove(flow.Id);
        said.Remove(flow.Id);
        chances.Forget(flow);
        steps.Forget(flow);
        afterFight.RemoveAll(k => k.Flow.Id == flow.Id);
        runs.RemoveAll(r => r.FlowId == flow.Id);
        confirms.RemoveAll(c => c.FlowId == flow.Id);
        foreach (var card in flow.Cards) errors.Remove(card.Id);
        Release(flow);
    }

    private static string Stamp(int ms) => "+" + Timing.SayMs(ms);

    private void Start(FlowItem flow, bool announce)
    {
        if (active.Contains(flow.Id)) return;
        active.Add(flow.Id);
        lastStart[flow.Id] = Clock;
        // One you said yes to is about whoever the prompt was about.
        if (!accepted.Contains(flow.Id) || !about.ContainsKey(flow.Id)) Note(flow);
        Greeted(flow);
        // It came true again while After was still waiting. The rest of After is dropped, and nothing is put back yet:
        // the flow still owns what it changed, with the value from before it first started.
        if (runs.RemoveAll(r => r.FlowId == flow.Id && r.Phase == Section.After) > 0)
        {
            foreach (var slot in slots.Values.Where(s => s.OwnerId == flow.Id)) slot.Overridden = false;
            confirms.RemoveAll(c => c.FlowId == flow.Id && c.Card.Section == Section.After && c.Card.Type != CardType.PlayerAction);
            Log.Add(flow, Did.Skipped, "the rest of After: When is true again");
        }
        switchedBy.Remove(FlowSwitch.Slot(flow.Id));
        if (TryLeft(flow.Id) <= 0) Log.Add(flow, Did.Started, Eval.Because(flow, Section.When, Last, true));
        Enqueue(flow, Section.Do, false, true, false);
        if (announce && config.NotifyInChat) Plugin.Notify($"Started {flow.Name}");
    }

    // after: how long before the first card. round: how many times Do Again sent it back here.
    private void Enqueue(FlowItem flow, Section section, bool releaseAfter, bool slot, bool oneShot, int after = 0, int round = 0)
    {
        runs.RemoveAll(r => r.FlowId == flow.Id && r.Phase == section);
        var all = flow.Active(section);
        foreach (var card in all) errors.Remove(card.Id);
        var cards = Picks.Choose(all, picked, flow.Id + "/" + section, Dice);
        if (section == Section.Do)
        {
            var out_ = all.Except(cards).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
            // Going around again: what was skipped stays out until its turn comes.
            if (round > 0 && sittingOut.TryGetValue(flow.Id, out var before)) out_.UnionWith(before);
            sittingOut[flow.Id] = out_;
        }

        var run = new Run { FlowId = flow.Id, Phase = section, ReleaseAfter = releaseAfter, Slot = slot, OneShot = oneShot, Round = round };
        var delay = after;
        foreach (var listed in cards)
        {
            if (listed.Type == CardType.Wait)
            {
                delay += Timing.Wait(listed, Dice);
                continue;
            }

            var due = Clock + TimeSpan.FromMilliseconds(delay);
            if (listed.Type != CardType.Command)
            {
                // A card with several values settles on one now, so everything after this sees a plain card.
                var card = RandomPick.Choose(listed, picked, Dice);
                // Two writes to the same slot at the same moment are one write. The last card wins and claims once.
                var key = SlotKey(card);
                var last = run.Items.Count > 0 ? run.Items[^1] : null;
                if (key is not null && last is not null && last.Due == due && SlotKey(last.Card) == key)
                    run.Items.RemoveAt(run.Items.Count - 1);
                run.Items.Add(new Work { Due = due, Card = card });
                continue;
            }

            var times = Math.Clamp(listed.Repeat <= 0 ? 1 : listed.Repeat, 1, 30);
            var gap = Timing.After(listed);
            for (var i = 0; i < times; i++)
            {
                // A repeated command picks again each time.
                run.Items.Add(new Work { Due = Clock + TimeSpan.FromMilliseconds(delay), Card = RandomPick.Choose(listed, picked, Dice) });
                if (i < times - 1) delay += gap;
            }
            delay += gap;
        }
        if (run.Items.Count == 0)
        {
            if (releaseAfter) Release(flow);
            return;
        }
        runs.Add(run);
    }

    // canHold: whether the pauses in Settings apply.
    private void Pump(bool canHold)
    {
        var dt = Clock - lastPump;
        lastPump = Clock;
        for (var i = later.Count - 1; i >= 0; i--)
        {
            var (due, flow, card, look) = later[i];
            if (due > Clock) continue;
            later.RemoveAt(i);
            if (look() is not { } wrong) continue;
            errors[card.Id] = wrong;
            Log.Add(flow, Did.Failed, $"{card.Title}: {wrong}");
        }
        foreach (var run in runs.ToArray())
        {
            var flow = config.Flows.Find(f => f.Id == run.FlowId);
            if (flow is null)
            {
                runs.Remove(run);
                continue;
            }

            if (canHold && Quiet(flow))
            {
                // Paused, so the gaps between cards keep their length.
                for (var i = run.Cursor; i < run.Items.Count; i++) run.Items[i].Due += dt;
                continue;
            }

            var again = false;
            while (run.Cursor < run.Items.Count && run.Items[run.Cursor].Due <= Clock)
            {
                var work = run.Items[run.Cursor];
                if (work.Card.Type == CardType.WaitUntil)
                {
                    var over = WaitUntil.Over(work.Card, Last);
                    var late = Clock - work.Due;
                    if (!over && late < TimeSpan.FromMilliseconds(WaitUntil.Limit(work.Card))) break;
                    run.Cursor++;
                    // The rest keeps its own gaps, counted from now.
                    Shift(run, run.Cursor, late);
                    if (over) continue;
                    var gaveUp = work.Card.Option == WaitUntil.Stop;
                    Log.Add(flow, Did.Skipped, $"{work.Card.Title}: it took too long, so {(gaveUp ? "the rest was skipped" : "the rest went on")}");
                    if (gaveUp)
                    {
                        SitOut(flow, run, run.Cursor, run.Items.Count);
                        run.Cursor = run.Items.Count;
                    }
                    continue;
                }
                if (work.Card.Type == CardType.Ask)
                {
                    if (!Asked(flow, run, work)) break;
                    continue;
                }
                if (Branch.IsMark(work.Card.Type))
                {
                    Turn(flow, run, work);
                    continue;
                }
                run.Cursor++;
                if (work.Card.Type == CardType.Again)
                {
                    if (run.Phase != Section.Do || !DoAgain.More(work.Card, run.Round, run.OneShot || run.ReleaseAfter)) continue;
                    // A new run takes the place of this one, so random picks are made again too.
                    Enqueue(flow, Section.Do, run.ReleaseAfter, run.Slot, run.OneShot, DoAgain.Gap(work.Card), run.Round + 1);
                    again = true;
                    break;
                }
                if (run.Phase == Section.Do && sittingOut.TryGetValue(flow.Id, out var rested)) rested.Remove(work.Card.Id);
                Apply(flow, run, work.Card);
            }
            if (again) continue;

            if (run.Cursor < run.Items.Count) continue;
            runs.Remove(run);
            if (run.ReleaseAfter) Release(flow);
        }
        AfterFight(canHold);
    }

    private static void Shift(Run run, int from, TimeSpan by)
    {
        for (var i = from; i < run.Items.Count; i++) run.Items[i].Due += by;
    }

    // At an Only If, Otherwise, or Either Way: goes on, or skips to the next of them.
    private void Turn(FlowItem flow, Run run, Work work)
    {
        var holds = false;
        if (work.Card.Type == CardType.OnlyIf)
        {
            Recall(flow.Id);
            try { holds = Branch.Holds(work.Card, Last); }
            finally { Recall(null); }
        }
        var at = run.Cursor;
        if (Branch.Jump(run.Items.ConvertAll(w => w.Card), at, holds) is not { } to)
        {
            run.Cursor++;
            return;
        }
        SitOut(flow, run, at + 1, to);
        // Once is enough for a list that goes around.
        if (work.Card.Type == CardType.OnlyIf && run.Round == 0) Log.Add(flow, Did.Skipped, $"{work.Card.Title}: not so, so its cards were skipped");
        run.Cursor = to;
        if (to >= run.Items.Count) return;
        // The waits that were skipped don't count.
        Shift(run, to, work.Due - run.Items[to].Due);
        if (run.Items[to].Card.Type == CardType.Otherwise) run.Cursor++;
    }

    // ---------- questions ----------

    private readonly Dictionary<string, string> answers = new(StringComparer.Ordinal);

    // Questions waiting for you, for the Prompts window.
    public List<Question> Questions => [.. runs.Where(r => r.Cursor < r.Items.Count && r.Items[r.Cursor] is { Asked: not null, Reply: null })
        .Select(r => (Run: r, Work: r.Items[r.Cursor], Flow: config.Flows.Find(f => f.Id == r.FlowId))).Where(q => q.Flow is not null)
        .Select(q => new Question(q.Run.FlowId, q.Flow!.Name, q.Work.Card, q.Work.Asked!, Question.Choices(q.Work.Card),
            Math.Max(0, (q.Work.Due + TimeSpan.FromMilliseconds(Question.Limit(q.Work.Card)) - Clock).TotalSeconds)))];

    public void Reply(Question question, string answer)
    {
        var run = runs.Find(r => r.FlowId == question.FlowId && r.Cursor < r.Items.Count && r.Items[r.Cursor].Card.Id == question.Card.Id && r.Items[r.Cursor].Asked is not null);
        if (run is not null) run.Items[run.Cursor].Reply = answer;
    }

    // True once it is answered or out of time.
    private bool Asked(FlowItem flow, Run run, Work work)
    {
        var card = work.Card;
        if (work.Asked is null)
        {
            Recall(flow.Id);
            try { work.Asked = Tokens.Fill(card.Value ?? string.Empty, Last).Trim(); }
            finally { Recall(null); }
            Log.Add(flow, Did.Asked, $"{card.Title}: waiting for an answer in Prompts");
            AskSerial++;
            return false;
        }
        var late = Clock - work.Due;
        if (work.Reply is null && late < TimeSpan.FromMilliseconds(Question.Limit(card))) return false;
        run.Cursor++;
        Shift(run, run.Cursor, late);
        if (work.Reply is { } reply)
        {
            answers[flow.Id] = reply;
            Log.Add(flow, Did.Ran, $"{card.Title}: {reply}");
            if (!card.Flag || reply == Question.Choices(card)[0]) return true;
        }
        else Log.Add(flow, Did.Skipped, $"{card.Title}: no answer, so the rest was skipped");
        SitOut(flow, run, run.Cursor, run.Items.Count);
        run.Cursor = run.Items.Count;
        return true;
    }

    // The player this flow is about: the one it started with, or else whoever would set it off now.
    public string AboutOf(FlowItem flow) => about.TryGetValue(flow.Id, out var who) && who.Length > 0 ? who : Subject.Of(flow, Last);

    private string[] SaidOf(FlowItem flow) => said.TryGetValue(flow.Id, out var pieces) && pieces.Length > 0 ? pieces : Subject.Said(flow, Last);

    // Who and what set it off, kept until it starts again.
    private void Note(FlowItem flow)
    {
        about[flow.Id] = Subject.Of(flow, Last);
        said[flow.Id] = Subject.Said(flow, Last);
        answers.Remove(flow.Id);
    }

    // For the cards of this flow. Null when done.
    private void Recall(string? flowId)
    {
        Last.About = flowId is null ? string.Empty : about.GetValueOrDefault(flowId, string.Empty);
        Last.Said = flowId is null ? [] : said.GetValueOrDefault(flowId, []);
        Last.Answer = flowId is null ? string.Empty : answers.GetValueOrDefault(flowId, string.Empty);
    }

    private ActResult Carry(string flowId, Card card, string by = "")
    {
        if (card.Type == CardType.FlowSet) return Switch(flowId, card);
        Recall(flowId);
        try { return Actions.Run(card, Last, by: by); }
        finally { Recall(null); }
    }

    // ---------- flows that switch flows ----------

    private (bool Running, bool On)? StateOf(string target)
    {
        target = target.Trim().TrimStart('=');
        if (FlowSwitch.FolderOf(target) is { } folder)
        {
            var inside = config.Flows.Where(f => Folders.Under(f.FolderKey, folder)).ToList();
            return (inside.Exists(f => active.Contains(f.Id)), inside.Count > 0 && FlowSwitch.RestsIn(config.FoldersOff, folder) is null);
        }
        return config.Flows.Find(f => f.Id == target) is { } flow ? (active.Contains(flow.Id), IsOn(flow)) : null;
    }

    private string WhyOff(FlowItem flow)
    {
        var folder = flow.Enabled ? RestsIn(flow) : null;
        var key = folder is null ? FlowSwitch.Slot(flow.Id) : FlowSwitch.ForFolder(folder).ToLowerInvariant();
        var who = switchedBy.GetValueOrDefault(key, "you");
        return folder is null ? $"{who} switched it off" : $"{who} switched folder {folder} off";
    }

    // Turns a flow or a folder on or off for a card.
    private ActResult Switch(string flowId, Card card)
    {
        var by = config.Flows.Find(f => f.Id == flowId);
        var folder = FlowSwitch.FolderOf(card.Value);
        var id = card.Value.Trim() == FlowSwitch.Self ? flowId : card.Value.Trim();
        var inside = folder is null ? config.Flows.Where(f => f.Id == id).ToList() : config.Flows.Where(f => Folders.Under(f.FolderKey, folder)).ToList();
        if (inside.Count == 0) return new ActResult(false, folder is null ? "That flow isn't in your list anymore." : $"Folder {folder} has no flows in it.");
        if (inside.Find(f => f.Id != flowId && Catalog.Fights(f)) is { } fights) return new ActResult(false, $"{fights.Name} uses an action or a macro, so only you can switch it.");
        var name = folder is null ? inside[0].Name : "Folder " + folder;
        if (folder is null && card.Flag && Catalog.Missing(inside[0]) is { Count: > 0 } gaps) return new ActResult(false, $"{name} is not ready to run: {gaps[0]}.");

        var was = folder is null ? inside[0].Enabled : FlowSwitch.FolderOn(config.FoldersOff, folder);
        var key = folder is null ? FlowSwitch.Slot(id) : FlowSwitch.Slot(card)!;
        if (was != card.Flag)
        {
            if (!flips.May(key, Clock)) return new ActResult(false, $"{name} was switched {FlipGuard.Most} times in half a minute. Two flows may be setting each other off.");
            Flip(key, card.Flag, by?.Name ?? string.Empty);
        }
        var said = $"{name} is {(card.Flag ? "on" : "off")}" + (was == card.Flag ? " already" : string.Empty);
        return new ActResult(true, said, FlowSwitch.Slot(card), was ? "on" : "off");
    }

    private void Flip(string key, bool on, string by)
    {
        if (FlowSwitch.FolderOf(key) is { } folder)
        {
            // Under its own name, not the one the slot is kept by.
            var path = config.Flows.Select(f => f.FolderKey).FirstOrDefault(f => Folders.Under(f, folder)) is { } full ? full[..folder.Length] : folder;
            FlowSwitch.SetFolder(config.FoldersOff, path, on);
        }
        else if (config.Flows.Find(f => FlowSwitch.Slot(f.Id) == key) is { } flow) flow.Enabled = on;
        if (on || by.Length == 0) switchedBy.Remove(key);
        else switchedBy[key] = by;
        config.Save();
    }

    private bool PutBack(string key, string original, out string error)
    {
        if (!FlowSwitch.IsSlot(key))
        {
            try { return Actions.Restore(key, original, out error); }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
        error = string.Empty;
        Flip(key, original == "on", string.Empty);
        return true;
    }

    // In a fight, your target is yours. The player is settled now, and the card runs when the fight is over.
    private bool KeepForAfter(FlowItem flow, Run run, Card card)
    {
        if (card.Type == CardType.GearSet && Last.Has("InCombat"))
        {
            afterFight.RemoveAll(k => k.Card.Id == card.Id);
            afterFight.Add(new Kept { Flow = flow, Card = card, At = Clock, Run = run });
            errors.Remove(card.Id);
            Log.Add(flow, Did.Skipped, card.Title + ": waits until the fight is over");
            return true;
        }
        if (card.Type != CardType.PlayerAction || !Last.Has("InCombat") || Last.Has("PvP")) return false;
        Recall(flow.Id);
        try
        {
            if (PlayerActs.Find(card, Last, out _) is not { } who) return false;
            afterFight.RemoveAll(k => k.Card.Id == card.Id);
            afterFight.Add(new Kept { Flow = flow, Card = PlayerActs.Settle(card, who, Tokens.Fill(card.Value, Last).Trim()), At = Clock });
        }
        finally { Recall(null); }
        errors.Remove(card.Id);
        Log.Add(flow, Did.Skipped, card.Title + ": waits until the fight is over");
        return true;
    }

    // Runs what waited for a fight to end, with the same gaps between the cards.
    private void AfterFight(bool canHold)
    {
        if (afterFight.Count == 0 && owed.Count == 0) return;
        // Gear for a flow that stopped meanwhile has no use any more.
        afterFight.RemoveAll(k => Clock - k.At > FightFor || !config.Flows.Contains(k.Flow) || k.Run is { Slot: true, Phase: Section.Do } && !active.Contains(k.Flow.Id));
        if (Last.Has("InCombat") || Last.Has("Dead") || Last.Has("BetweenAreas"))
        {
            foreach (var kept in afterFight) kept.Due = null;
            return;
        }
        // Another card is about to change it anyway, and takes over what to put back.
        foreach (var key in owed.Keys.Where(k => !afterFight.Exists(a => SlotKey(a.Card) == k)).ToList())
        {
            var (flow, original) = owed[key];
            owed.Remove(key);
            GiveBack(flow, key, original);
        }
        foreach (var group in afterFight.Where(k => !canHold || !Quiet(k.Flow)).GroupBy(k => k.Flow).ToList())
        {
            if (!group.Any(k => k.Due is null)) continue;
            var first = group.Min(k => k.At);
            foreach (var kept in group) kept.Due = Clock + (kept.At - first);
        }
        foreach (var kept in afterFight.ToArray())
        {
            if (kept.Due is not { } due || due > Clock || (canHold && Quiet(kept.Flow))) continue;
            afterFight.Remove(kept);
            Finish(kept.Flow, kept.Run, kept.Card, Carry(kept.Flow.Id, kept.Card, kept.Flow.Name));
        }
    }

    private void Apply(FlowItem flow, Run run, Card card)
    {
        // Some cards, such as a plugin switch, still run by hand with Run Once. They stay that way, since there is no stop to put them back.
        if (run.OneShot && CardType.IsSlotted(card) && CardTable.Find(card.Type)?.OnceToo?.Invoke(card) != true)
        {
            errors[card.Id] = "Skipped by Run Once. This card needs the flow on, so it can be put back.";
            Log.Add(flow, Did.Skipped, card.Title + ": needs the flow on, so it can be put back");
            return;
        }

        if (!Last.LoggedIn && !LoggedOut.Runs(card))
        {
            errors[card.Id] = "Skipped. This card needs a character logged in.";
            Log.Add(flow, Did.Skipped, card.Title + ": needs a character logged in");
            return;
        }

        var key = SlotKey(card);
        if (run.Slot && key is not null && Blocked(flow, key, out var owner))
        {
            errors[card.Id] = $"{owner} holds this with a higher priority.";
            Log.Add(flow, Did.Skipped, $"{card.Title}: {owner} holds this with a higher priority");
            return;
        }

        if (KeepForAfter(flow, run, card)) return;
        Finish(flow, run, card, Carry(flow.Id, card, flow.Name));
    }

    // Writes down how a card went, and claims what it changed. No run: a player action that waited for a fight to end.
    private void Finish(FlowItem flow, Run? run, Card card, ActResult result)
    {
        if (card.Type == CardType.SaveValue && result.Ok) unsaved = true;
        if (result.NeedsConfirm)
        {
            var ask = result.Ask ?? card;
            confirms.RemoveAll(c => c.Card.Id == ask.Id);
            confirms.Add(new Confirm(flow.Id, flow.Name, ask, result.Ask is null ? TimeSpan.MaxValue : Clock + AskFor));
            errors[card.Id] = "Waiting for a yes in Prompts.";
            Log.Add(flow, Did.Asked, card.Title + ": waiting for a yes in Prompts");
            AskSerial++;
            return;
        }
        if (!result.Ok)
        {
            errors[card.Id] = result.Detail;
            Log.Add(flow, Did.Failed, $"{card.Title}: {result.Detail}");
            Plugin.Log.Warning("Flow \"{Name}\" card failed: {Detail}", flow.Name, result.Detail);
            return;
        }
        errors.Remove(card.Id);
        Log.Add(flow, Did.Ran, result.Detail.Length == 0 || result.Detail == card.Title ? card.Title : $"{card.Title}: {result.Detail}");
        if (result.Look is { } look) later.Add((Clock + TimeSpan.FromSeconds(5), flow, card, look));
        if (run is not { Slot: true } || result.SlotKey is null || result.Original is null) return;

        if (run.Phase == Section.After)
        {
            // An After card that writes a slot this flow owns overrides the restore on purpose.
            if (slots.TryGetValue(result.SlotKey, out var mine) && mine.OwnerId == flow.Id) mine.Overridden = true;
            return;
        }
        Claim(flow, card, result.SlotKey, result.Original, result.Set);
        if (result.SlotKey == "glamour") Relook();
    }

    // A whole design went on or off under pieces other cards put on. They go on again, over what is there now.
    private void Relook()
    {
        foreach (var (key, slot) in slots.Where(s => Outfit.IsSlot(s.Key)).ToList())
        {
            if (Now(key) is not { } under || under == slot.Ours || !active.Contains(slot.OwnerId)) continue;
            if (config.Flows.Find(f => f.Id == slot.OwnerId) is not { } flow || flow.Cards.Find(c => c.Id == slot.CardId) is not { } card) continue;
            slot.Original = under;
            var result = Carry(flow.Id, RandomPick.Current(card, picked, Dice));
            if (!result.Ok) { errors[card.Id] = result.Detail; continue; }
            slot.Ours = Now(key) ?? string.Empty;
            Remember(flow, slot.Keep, key, under, result.Set);
        }
    }

    private bool Blocked(FlowItem flow, string key, out string ownerName)
    {
        ownerName = string.Empty;
        if (!slots.TryGetValue(key, out var slot) || slot.OwnerId == flow.Id) return false;
        var owner = config.Flows.Find(f => f.Id == slot.OwnerId);
        if (owner is null || !active.Contains(owner.Id) || owner.Priority <= flow.Priority) return false;
        ownerName = owner.Name;
        return true;
    }

    // The first owner captures the original. Later owners take the slot but not the original.
    private void Claim(FlowItem flow, Card card, string key, string original, string? set)
    {
        // Putting back its own switch would start it again.
        if (FlowSwitch.Holds(key, flow)) return;
        if (!slots.TryGetValue(key, out var slot))
        {
            if (owed.Remove(key, out var before)) original = before.Original;
            // Still the way a flow left it when the last session ended, so the real original is the one from then.
            else if (Leftovers.Find(config.Leftovers, Last.CharacterKey, key) is { } left && left.Ours == Leftovers.Plain(key, original)) original = left.Original;
            slots[key] = new Slot { Original = original, OwnerId = flow.Id, CardId = card.Id, Keep = card.Keep, Ours = Outfit.IsSlot(key) ? Now(key) ?? string.Empty : string.Empty };
            Remember(flow, card.Keep, key, original, set);
            return;
        }
        if (slot.OwnerId != flow.Id) slot.Overridden = false;
        slot.OwnerId = flow.Id;
        slot.CardId = card.Id;
        slot.Keep = card.Keep;
        if (Outfit.IsSlot(key)) slot.Ours = Now(key) ?? string.Empty;
        Remember(flow, card.Keep, key, slot.Original, set);
    }

    private void Release(FlowItem flow)
    {
        // Single pieces first: what they put back can be part of a whole design that comes off after them.
        var mine = slots.Where(s => s.Value.OwnerId == flow.Id).Select(s => s.Key).OrderByDescending(Outfit.IsSlot).ToList();
        foreach (var key in mine)
        {
            var slot = slots[key];
            if (!slot.Overridden && NextOwner(flow, key) is { } next)
            {
                // Hand the slot to the next active flow and apply its card. The original stays as it was.
                slot.OwnerId = next.Flow.Id;
                slot.CardId = next.Card.Id;
                slot.Keep = next.Card.Keep;
                var result = Carry(next.Flow.Id, next.Card);
                if (Outfit.IsSlot(key)) slot.Ours = Now(key) ?? string.Empty;
                if (!result.Ok) errors[next.Card.Id] = result.Detail;
                else Remember(next.Flow, next.Card.Keep, key, slot.Original, result.Set);
                continue;
            }

            slots.Remove(key);
            if (slot.Overridden || slot.Keep || flow.OnStop == StopMode.Keep)
            {
                Forget(key);
                continue;
            }
            // Gear can't change in a fight.
            if (key == GearSets.Slot && Last.Has("InCombat")) owed[key] = (flow, slot.Original);
            else GiveBack(flow, key, slot.Original);
        }
    }

    private void GiveBack(FlowItem flow, string key, string original)
    {
        if (!PutBack(key, original, out var error))
        {
            Plugin.Log.Warning("Flow \"{Name}\" could not restore {Key}: {Error}", flow.Name, key, error);
            Plugin.Notify($"{flow.Name}: could not put back {SlotName(key)}. {error}");
            Log.Add(flow, Did.Failed, $"could not put back {SlotName(key)}: {error}");
            return;
        }
        Forget(key);
        Log.Add(flow, Did.PutBack, SlotName(key));
        if (key == "glamour") Relook();
        if (Actions.LookBack(key, original) is { } look && flow.Cards.Find(c => SlotKey(c) == key) is { } card)
            later.Add((Clock + TimeSpan.FromSeconds(5), flow, card, look));
    }

    private (FlowItem Flow, Card Card)? NextOwner(FlowItem leaving, string key)
    {
        foreach (var flow in Ordered())
        {
            if (flow.Id == leaving.Id || !active.Contains(flow.Id)) continue;
            Card? found = null;
            foreach (var candidate in flow.Active(Section.Do).Where(c => !SitsOut(flow, c)).Select(c => RandomPick.Current(c, picked, Dice)))
            {
                if (SlotKey(candidate) == key) found = candidate;
            }
            if (found is not null) return (flow, found);
        }
        return null;
    }

    // Slot key for a Plugin control card. Empty for the pauses, which put themselves back.
    public static string? ControlSlot(Card card)
    {
        var name = (card.Value ?? string.Empty).Trim();
        return card.Option switch
        {
            "pandora-feature" when name.Length > 0 => "pandora:" + name,
            "yesalready" => "yesalready",
            "orchestrion-song" => "orchestrion",
            "customize-profile" when name.Length > 0 => "customize:" + name,
            "yesalready-feature" when name.Length > 0 => "yesalready:" + name,
            _ => null,
        };
    }

    // Slot key for a Plugin function card: the function and every value but the last, which is the one being set.
    public static string CallSlot(Card card)
    {
        var args = (card.Extra ?? string.Empty).Split('\n');
        return "call:" + string.Join('\n', [card.Value.Trim(), .. args[..^1]]);
    }

    // A slot key in words, for the log.
    private static string SlotName(string key)
    {
        var bits = key.Split(':');
        return bits[0] switch
        {
            "setting" => "game setting " + bits[^1],
            "status" => "online status",
            "glamour" => "your look",
            "look" => Outfit.SlotName(key),
            "moodle-made" => "a temporary Moodle",
            _ when key.StartsWith(PlateCards.Slot, StringComparison.Ordinal) => "a nameplate",
            "penumbra" => "Penumbra mod " + key["penumbra:".Length..],
            "yesalready" => bits.Length > 1 ? "YesAlready " + bits[1] : "YesAlready",
            "pandora" => "Pandora's Box " + bits[^1],
            "orchestrion" => "Orchestrion's song",
            "customize" => "Customize+ " + key["customize:".Length..],
            "moodle" => "Moodles",
            "title" => "your title",
            Leftovers.Comment => "your search comment",
            Leftovers.ModCollection => "your Penumbra collection",
            "bard" => "a muted bard",
            GearSets.Slot => "your gear set",
            HudLayouts.Slot => "your HUD layout",
            CardType.Walk => "walking or running",
            "minion" => "your minion",
            "mount" => "your mount",
            "accessory" => "your fashion accessory",
            "plugin" or "collection" => key[(bits[0].Length + 1)..],
            "flow" or "folder" => FlowSwitch.SlotName(key),
            "call" => key["call:".Length..].Split('\n')[0],
            _ => key,
        };
    }

    public static string? SlotKey(Card card) => card.Type switch
    {
        CardType.Setting => $"setting:{(string.IsNullOrWhiteSpace(card.Option) ? "System" : card.Option.Trim())}:{card.Value.Trim()}",
        CardType.Online => "status",
        CardType.SearchComment when card.Back => Leftovers.Comment,
        CardType.PenumbraCollection when card.Back => Leftovers.ModCollection,
        CardType.Glamour or CardType.GlamourRevert => "glamour",
        CardType.GlamourItem or CardType.GlamourShow => Outfit.SlotOf(card),
        CardType.MoodleMade => MadeMoodles.SlotOf(card),
        CardType.PlateLine or CardType.PlateMark or CardType.PlatePart => PlateCards.SlotOf(card),
        CardType.PenumbraMod when !string.IsNullOrWhiteSpace(card.Option) => "penumbra:" + card.Option.Trim(),
        CardType.PluginControl => ControlSlot(card),
        CardType.Moodle => Moodles.Slot(card, card.Extra, card.Value),
        CardType.Title => Titles.Slot(card),
        CardType.GearSet => GearSets.Slot,
        CardType.BardMute => BardSpots.Slot + card.Id,
        CardType.HudLayout => HudLayouts.Slot,
        CardType.Walk => CardType.Walk,
        CardType.Minion => "minion",
        CardType.MountUse => "mount",
        CardType.AccessoryUse => "accessory",
        CardType.FlowSet => FlowSwitch.Slot(card),
        CardType.PluginSet => "plugin:" + card.Value.Trim().ToLowerInvariant(),
        CardType.Collection => "collection:" + card.Value.Trim(),
        CardType.PluginCall when CardType.IsSlotted(card) => CallSlot(card),
        _ => null,
    };

    private bool Quiet(FlowItem flow) => QuietRules.Holding(config, Last, flow) is not null;

    private IEnumerable<FlowItem> Ordered() =>
        config.Flows.OrderByDescending(f => f.Priority).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase);

    private sealed class Slot
    {
        public string Original = string.Empty;
        // What the card made of it. Only kept for pieces of your look.
        public string Ours = string.Empty;
        public string OwnerId = string.Empty;
        // The card that set it last.
        public string CardId = string.Empty;
        public bool Keep;
        public bool Overridden;
    }

    private sealed class Work
    {
        public TimeSpan Due;
        public Card Card = new();
        // For Ask a Question: the question once it is up, and what you picked.
        public string? Asked;
        public string? Reply;
    }

    private sealed class Run
    {
        public string FlowId = string.Empty;
        public Section Phase;
        public bool ReleaseAfter;
        public bool Slot;
        public bool OneShot;
        public int Round;
        public int Cursor;
        public List<Work> Items = [];
    }
}
