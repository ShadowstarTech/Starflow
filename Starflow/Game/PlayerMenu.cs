using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Ipc;

namespace Starflow;

// Right-click a player: put them on your regulars or on a saved list of players. Works in the game's own menus, and in
// Chat 2's through the way in it publishes.
internal static class PlayerMenu
{
    private const int ListsMax = 15;

    private static ICallGateSubscriber<string>? register;
    private static ICallGateSubscriber<string, object?>? unregister;
    private static ICallGateSubscriber<object?>? available;
    private static ICallGateSubscriber<string, PlayerPayload?, ulong, Payload?, SeString?, SeString?, object?>? invoke;
    private static string? chatId;

    private static Configuration Cfg => Plugin.Instance.Configuration;

    public static void Start()
    {
        Plugin.ContextMenu.OnMenuOpened += OnOpened;
        try
        {
            var plugins = Plugin.PluginInterface;
            register = plugins.GetIpcSubscriber<string>("ChatTwo.Register");
            unregister = plugins.GetIpcSubscriber<string, object?>("ChatTwo.Unregister");
            available = plugins.GetIpcSubscriber<object?>("ChatTwo.Available");
            invoke = plugins.GetIpcSubscriber<string, PlayerPayload?, ulong, Payload?, SeString?, SeString?, object?>("ChatTwo.Invoke");
            available.Subscribe(Join);
            invoke.Subscribe(OnChat);
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "No way into Chat 2's menu"); }
        Join();
    }

    public static void Stop()
    {
        Plugin.ContextMenu.OnMenuOpened -= OnOpened;
        try
        {
            available?.Unsubscribe(Join);
            invoke?.Unsubscribe(OnChat);
            if (chatId is not null) unregister?.InvokeAction(chatId);
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Chat 2 was already gone"); }
        chatId = null;
    }

    // Chat 2 may not be there, or may start later and say so.
    private static void Join()
    {
        try { chatId = register?.InvokeFunc(); }
        catch (Exception) { chatId = null; }
    }

    // What to offer for one player, and what a click does.
    private static List<(string Label, bool On, Action Click)> Offers(string who)
    {
        var name = who.Split('@')[0];
        var regular = Cfg.Venue.Regulars.Find(r => r.Name.Equals(who, StringComparison.OrdinalIgnoreCase)) ?? Regulars.Find(Cfg.Venue.Regulars, who);
        var offers = new List<(string, bool, Action)>
        {
            ("Your Regulars", regular is not null, () =>
            {
                // A note is more than a click should throw away.
                if (regular is { Note.Length: > 0 }) { Plugin.Notify($"You have a note on {name}, so remove them in the Venue window: /fl venue"); return; }
                if (regular is null) Regulars.Add(Cfg.Venue.Regulars, who);
                else Cfg.Venue.Regulars.Remove(regular);
                Done(name, "your regulars", regular is null);
            }),
        };
        foreach (var list in SavedLists.OfPlayers(Cfg.Lists).Take(ListsMax))
            offers.Add((list.Name, SavedLists.Holds(list, who), () => Done(name, list.Name, SavedLists.Switch(Cfg.Flows, list, who))));
        return offers;
    }

    private static void Done(string name, string list, bool on)
    {
        Cfg.Save();
        Plugin.Notify(on ? $"{name} is on {list} now." : $"{name} is off {list}.");
    }

    // The menu says which way a click goes.
    private static string Say(string label, bool on) => (on ? "Remove from " : "Add to ") + label;

    private static void OnOpened(IMenuOpenedArgs args)
    {
        if (!Cfg.PlayerMenu || args.MenuType != ContextMenuType.Default || args.Target is not MenuTargetDefault target) return;
        var world = target.TargetHomeWorld.ValueNullable?.Name.ToString() ?? string.Empty;
        // Only players have a home world. An NPC or an item doesn't.
        if (string.IsNullOrWhiteSpace(target.TargetName) || world.Length == 0) return;
        var who = $"{target.TargetName}@{world}";
        args.AddMenuItem(new MenuItem
        {
            Name = "Starflow",
            PrefixChar = 'S',
            PrefixColor = 45,
            IsSubmenu = true,
            OnClicked = clicked => clicked.OpenSubmenu("Starflow", Offers(who).ConvertAll<IMenuItem>(o => new MenuItem
            {
                Name = Say(o.Label, o.On),
                PrefixChar = 'S',
                PrefixColor = 45,
                OnClicked = _ => o.Click(),
            })),
        });
    }

    // Chat 2 asks for this while it draws its menu.
    private static void OnChat(string id, PlayerPayload? sender, ulong contentId, Payload? payload, SeString? from, SeString? message)
    {
        if (id != chatId || !Cfg.PlayerMenu || (payload as PlayerPayload ?? sender) is not { } player) return;
        var world = player.World.ValueNullable?.Name.ToString() ?? string.Empty;
        if (player.PlayerName.Length == 0 || !ImGui.BeginMenu("Starflow")) return;
        foreach (var (label, on, click) in Offers(world.Length > 0 ? $"{player.PlayerName}@{world}" : player.PlayerName))
            if (ImGui.Selectable(Say(label, on))) click();
        ImGui.EndMenu();
    }
}
