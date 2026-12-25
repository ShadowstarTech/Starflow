using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Sound;

namespace Starflow;

// Silences the notes of one bard. The game has no such setting, so this looks through the sounds that are playing on
// every frame, and turns down the notes that come from where that bard stands. The game's own sound thread changes the
// list, so it is only read while holding the game's lock. Off until it is turned on in Settings.
internal static unsafe partial class BardMute
{
    // Far more than the game plays at once. Stops the walk if the list ever loops.
    private const int Most = 1024;
    private const int LookEveryMs = 200;

    // Card id to the names it mutes.
    private static readonly Dictionary<string, string> muted = new(StringComparer.Ordinal);
    private static readonly List<BardSpots.Bard> bards = [];
    private static long lookedAt;

    // Notes turned down since Starflow loaded, for the check.
    public static int Silenced { get; private set; }
    public static bool Active => muted.Count > 0;

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TryEnterCriticalSection(void* section);

    [LibraryImport("kernel32.dll")]
    private static partial void LeaveCriticalSection(void* section);

    public static ActResult Mute(Card card, World world)
    {
        if (!Plugin.Instance.Configuration.MuteBards) return new ActResult(false, "Turn on Allow Muting One Bard in Settings first.");
        var names = card.Extra.Trim().Length > 0 ? card.Extra.Trim() : Subject.Name(world.About);
        if (names.Length == 0) return new ActResult(false, "No name is picked, and nobody set off this flow.");
        muted[card.Id] = names;
        Mark(true);
        return new ActResult(true, "Muted " + ValueList.Say(names, false), Engine.SlotKey(card), string.Empty);
    }

    public static void Hear(string cardId)
    {
        if (muted.Remove(cardId) && muted.Count == 0) Mark(false);
    }

    public static void Stop()
    {
        muted.Clear();
        bards.Clear();
        Mark(false);
    }

    // On disk while it runs. If the game went down in the meantime, it stays off the next time.
    private static void Mark(bool on)
    {
        var cfg = Plugin.Instance.Configuration;
        if (cfg.MuteBardsRunning == on) return;
        cfg.MuteBardsRunning = on;
        cfg.Save();
    }

    public static void CheckLast(Configuration cfg)
    {
        if (!cfg.MuteBardsRunning) return;
        cfg.MuteBards = cfg.MuteBardsRunning = false;
        cfg.Save();
        Plugin.Notify("The game closed while Starflow was muting a bard, so that is off now. You can turn it back on in Settings.");
    }

    public static void Tick()
    {
        if (muted.Count == 0) return;
        try
        {
            var now = Environment.TickCount64;
            if (now - lookedAt >= LookEveryMs)
            {
                lookedAt = now;
                Look();
            }
            if (bards.Exists(b => b.Muted)) Quiet();
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Muting a bard failed, so it stopped");
            Stop();
        }
    }

    private static void Look()
    {
        bards.Clear();
        foreach (var player in Plugin.ObjectTable.OfType<IPlayerCharacter>())
        {
            var body = (Character*)player.Address;
            if (body is null || body->Mode != CharacterModes.Performance) continue;
            var name = player.Name.TextValue;
            bards.Add(new(player.Position.X, player.Position.Y, player.Position.Z, muted.Values.Any(spec => Eval.Sender(name, spec))));
        }
    }

    private static void Quiet()
    {
        var sounds = SoundManager.Instance();
        if (sounds is null || sounds->Disabled) return;
        // Busy means the sound thread has it. The next frame is soon enough.
        if (!TryEnterCriticalSection(&sounds->CriticalSection)) return;
        try
        {
            var sound = sounds->ActiveSoundDataListHead;
            for (var i = 0; sound is not null && i < Most; i++, sound = (SoundData*)sound->Next)
            {
                // Only music has a note.
                if (!sound->IsActive || sound->MidiNote < 0 || !sound->IsPositional || sound->Volume <= 0) continue;
                if (!BardSpots.Mutes(sound->PosX, sound->PosY, sound->PosZ, bards)) continue;
                sound->SetVolume(0f, 0);
                Silenced++;
            }
        }
        finally { LeaveCriticalSection(&sounds->CriticalSection); }
    }
}
