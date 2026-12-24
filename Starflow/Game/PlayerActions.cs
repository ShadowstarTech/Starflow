using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace Starflow;

// Carries out a Player Action card. PlayerActs decides who and what.
internal static class PlayerActions
{
    public static ActResult Run(Card card, World world, bool confirmed)
    {
        var key = PlayerActs.Key(card);
        if (world.Has("PvP")) return new ActResult(false, "Player actions are off in PvP.");
        // The engine keeps the card until the fight is over. This is for a yes in Prompts during one.
        if (world.Has("InCombat")) return new ActResult(false, "You're in combat. Try again after the fight.");
        if (key == "mark" && world.Has("InDuty")) return new ActResult(false, "Marks are left to you in a duty.");
        if (PlayerActs.Find(card, world, out var why) is not { } who) return new ActResult(false, why);

        if (PlayerActs.AsksFirst(key) && !confirmed)
        {
            var ask = PlayerActs.Settle(card, who, PlayerActs.Settled(card) ? card.Value : Tokens.Fill(card.Value, world).Trim());
            return new ActResult(true, "Waiting for a yes", NeedsConfirm: true, Ask: ask);
        }

        if (key == "tell")
        {
            if (who.World.Length == 0) return new ActResult(false, $"{who.Name}'s home world is not known, so a tell can't be sent.");
            var text = confirmed ? card.Value : Tokens.Fill(card.Value, world).Trim();
            return Sent(ChatSender.TrySend($"/tell {who.Key} {text}", out var error), $"Told {who.Name}: {text}", error);
        }

        if (who.Person is null || Plugin.ObjectTable.SearchByEntityId(who.Person.Id) is not { } them) return new ActResult(false, $"{who.Name} is not close enough.");
        var done = $"{PlayerActs.Name(key)}: {who.Name}";
        switch (key)
        {
            case "examine":
                return Examine(them) ? new ActResult(true, done) : new ActResult(false, "The game's examine window is not there.");
            case "plate":
                return Plate(them) ? new ActResult(true, done) : new ActResult(false, "The game's adventurer plate window is not there.");
            case "target":
                Plugin.TargetManager.Target = them;
                return new ActResult(true, done);
            case "focus":
                Plugin.TargetManager.FocusTarget = them;
                return new ActResult(true, done);
        }

        var command = key == "emote" ? EmoteWatch.CommandOf(card.Value) : PlayerActs.Command(key, card.Value);
        if (command is null) return new ActResult(false, key == "emote" ? $"No emote called {card.Value.Trim()}." : $"No sign called {card.Value.Trim()}.");
        var before = Plugin.TargetManager.Target;
        Plugin.TargetManager.Target = them;
        try
        {
            return Sent(ChatSender.TrySend(command, out var error), done, error);
        }
        finally
        {
            Plugin.TargetManager.Target = before;
        }
    }

    private static ActResult Sent(bool ok, string done, string error) => new(ok, ok ? done : error);

    private static unsafe bool Examine(IGameObject them)
    {
        var agent = AgentInspect.Instance();
        if (agent is null) return false;
        agent->ExamineCharacter(them.EntityId);
        return true;
    }

    private static unsafe bool Plate(IGameObject them)
    {
        var agent = AgentCharaCard.Instance();
        if (agent is null) return false;
        agent->OpenCharaCard((GameObject*)them.Address);
        return true;
    }
}
