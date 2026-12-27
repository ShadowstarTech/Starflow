using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The State and Game Window cards. The ones that are true now are green in the list.
public sealed partial class MainWindow
{
    private void EditState(Configuration cfg, Card card, World here)
    {
        EditList(cfg, card, new ListSpec("States", GameData.StateRows, "Search: photo, housing, bard...")
        {
            CanAll = true,
            Now = i => here.Known && here.Has(i.Key),
            Name = StateTable.Label,
        });
        var picked = Eval.Words(card.Value);
        if (picked.Length == 1 && StateTable.Find(picked[0]) is { } info) ImGui.TextDisabled(info.Hint);
        if (card.Section == Section.When && picked.Any(v => LoggedOut.Asks(v, card.Not)))
            Ui.Wrapped(Ui.Grey, "Plugin, game setting, banner, sound, speech, and webhook cards work here. The rest wait for a character, so put them in a flow of their own.");
    }

    private void EditWaitUntil(Configuration cfg, Card card, World here)
    {
        string[] keys = [string.Empty, "not"], names = ["This Is True", "This Is Over"];
        Choice(cfg, "Until", keys, names, v => card.Not = v.Length > 0, card.Not ? "not" : string.Empty);
        EditState(cfg, card, here);
        Seconds(cfg, "For Up To", WaitUntil.Limit(card) / 1000f, 1, WaitUntil.Most / 1000f, v => card.WaitMs = (int)MathF.Round(v * 1000));
        Choice(cfg, "After That", WaitUntil.ThenKeys, WaitUntil.ThenNames, v => card.Option = v, card.Option);
        ImGui.TextDisabled("The cards after this one wait. When and Until are still checked.");
    }

    private void EditGameWindow(Configuration cfg, Card card, World here)
    {
        EditList(cfg, card, new ListSpec("Windows", GameData.WindowRows, "Search: bag, map, pf...")
        {
            CanAll = true,
            Here = Named([.. WindowTable.OpenNow(here.Windows)]),
            HereLabel = "Open Now",
            Now = i => WindowTable.Open(here.Windows, i.Key),
        });
        ImGui.TextWrapped("To do something when it closes, put that in After. For while it's closed, right-click the card and pick Set to Not.");
        if (Eval.AnyWord("Party Finder", card.Value))
            ImGui.TextWrapped("This is the window only. For when you have a listing up, use the State card and pick Party Finder Listing Up.");
    }
}
