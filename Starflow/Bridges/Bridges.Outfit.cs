using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Starflow;

// Glamourer: one place, one switch. Bridges.Glamourer has the whole designs.
internal static partial class Bridges
{
    private const string GlamourerOff = "Glamourer is not answering. Is it on?";
    private const ulong Once = 1, Equipment = 2;

    // What Glamourer says you look like, or null when it doesn't answer.
    private static JObject? Look()
    {
        try
        {
            var (code, state) = Plugin.PluginInterface.GetIpcSubscriber<int, uint, (int, JObject?)>("Glamourer.GetState").InvokeFunc(0, 0u);
            return code == 0 ? state : null;
        }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Glamourer state could not be read"); return null; }
    }

    // One slot of Outfit, as text: "item,dye,dye", or "on" and "off".
    public static string? LookNow(string slot)
    {
        if (Look() is not { } look) return null;
        var name = slot[Outfit.Slot.Length..];
        try
        {
            if (name == Outfit.Glasses) return new Worn(Outfit.GlassesNumber(look["Bonus"]?["Glasses"]?["BonusId"]?.Value<ulong>() ?? 0), 0, 0).ToString();
            if (Array.Find(Outfit.Places, p => p.Key == name) is { } place)
                return look["Equipment"]?[place.Saved] is { } on ? new Worn(on["ItemId"]?.Value<ulong>() ?? 0, on["Stain"]?.Value<byte>() ?? 0, on["Stain2"]?.Value<byte>() ?? 0).ToString() : null;
            var part = Array.Find(Outfit.Parts, p => p.Key == name);
            return part.Saved is not null && look["Equipment"]?[part.Saved]?[part.Field] is { } shown ? shown.Value<bool>() ? "on" : "off" : null;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            Plugin.Log.Verbose(ex, "Glamourer's {Slot} could not be read", slot);
            return null;
        }
    }

    // stay: it also stays on when your gear changes.
    public static bool SetLook(string slot, string look, bool stay, out string error)
    {
        var name = slot[Outfit.Slot.Length..];
        var flags = Equipment | (stay ? 0 : Once);
        try
        {
            int code;
            if (Array.Find(Outfit.Parts, p => p.Key == name) is { Id: > 0 } part)
                code = Plugin.PluginInterface.GetIpcSubscriber<int, ulong, bool, uint, ulong, int>("Glamourer.SetMetaState").InvokeFunc(0, part.Id, look == "on", 0u, flags);
            else if (Array.Find(Outfit.Places, p => p.Key == name) is not { } place || Worn.Read(look) is not { } worn)
            {
                error = "That place can't be read.";
                return false;
            }
            else if (name == Outfit.Glasses)
                code = Plugin.PluginInterface.GetIpcSubscriber<int, byte, ulong, uint, ulong, int>("Glamourer.SetBonusItem").InvokeFunc(0, place.Id, worn.Item, 0u, flags);
            else
                code = Plugin.PluginInterface.GetIpcSubscriber<int, byte, ulong, IReadOnlyList<byte>, uint, ulong, int>("Glamourer.SetItem.V3").InvokeFunc(0, place.Id, worn.Item, [worn.Dye1, worn.Dye2], 0u, flags);
            error = code is 0 or 1 ? string.Empty : code == 5 ? "Glamourer says that item doesn't go there." : "Glamourer answered: " + GlamourerCode(code);
            return error.Length == 0;
        }
        catch (Dalamud.Plugin.Ipc.Exceptions.IpcNotReadyError) { error = GlamourerOff; }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Glamourer could not change {Slot}", slot);
            error = "Glamourer: " + ex.Message;
        }
        return false;
    }

    public static ActResult RunLook(Card card)
    {
        var slot = Outfit.SlotOf(card)!;
        if (LookNow(slot) is not { } was) return new ActResult(false, GlamourerOff);
        string next;
        if (card.Type == CardType.GlamourShow) next = card.Flag ? "on" : "off";
        else
        {
            var place = Outfit.Place(card);
            if (Worn.Read(was) is not { } now || GameData.WornAt(place.Key) is not { } real) return new ActResult(false, "Your gear can't be read right now.");
            if (Outfit.Next(card, now, real, GameData.DyeNumbers, Random.Shared.Next) is not { } worn) return new ActResult(false, Outfit.Kind(card) == Outfit.Dye ? "No dye is picked." : "No item is picked.");
            next = worn.ToString();
        }
        return SetLook(slot, next, card.Type == CardType.GlamourShow || card.Flag, out var error) ? new ActResult(true, Outfit.Chip(card), slot, was) : new ActResult(false, error);
    }
}
