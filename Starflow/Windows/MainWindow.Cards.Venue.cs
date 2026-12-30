using System;
using Dalamud.Bindings.ImGui;

namespace Starflow.Windows;

// The editors for Cards/VenueCards.cs.
public sealed partial class MainWindow
{
    private bool EditVenueCard(Configuration cfg, Card card, World here)
    {
        switch (card.Type)
        {
            case CardType.Opening:
                Choice(cfg, "True When", OpenHours.Keys, OpenHours.Names, v => card.Option = v, card.Option);
                if (card.Option is OpenHours.Soon or OpenHours.Closing)
                {
                    var minutes = OpenHours.Minutes(card);
                    if (ImGui.InputInt("Minutes Ahead", ref minutes, 5)) { card.Number = Math.Clamp(minutes, 1, OpenHours.SoonMost); cfg.Save(); }
                }
                VenueButton("Set Your Hours", "Hours");
                return true;
            case CardType.GreetOnce:
                Choice(cfg, "Who", People.WhoKeys, People.WhoNames, v => card.Option = Swap(card.Option, People.WhoKeys, v), People.Pick(card.Option, People.WhoKeys));
                EditPeople(cfg, card, here, "Named", "Nobody picked, so anyone counts.");
                Yalms(cfg, card, "Within (Yalms)", Greets.RangeUsual, 1, People.RangeMax);
                Seconds(cfg, "Stays True For", (float)Greets.Stays(card), 1, 300, v => card.WaitMs = (int)MathF.Round(v * 1000), tip: "How long the flow has for one player before it moves on to the next.");
                ImGui.TextWrapped("One player at a time, and each once a night. {who} is their name and {whofirst} their first name. Set the flow to Prompt, and it greets once you say yes. Leave Hold to Stop at 0.");
                if (VenueBook.Greeted.Count > 0 && ImGui.SmallButton("Forget Who Was Greeted")) VenueBook.Greeted.Clear();
                return true;
            case CardType.DoorIs:
                Choice(cfg, "Count", DoorCount.Keys, DoorCount.Names, v => card.Option = v, card.Option);
                Number(cfg, "Visitors", card, 9999, ">=50");
                ImGui.TextWrapped("The numbers come from a Door Count card in a flow that is on.");
                return true;
            case CardType.SongChange:
                StaysTrue(cfg, card);
                ImGui.TextWrapped("{song} is the one it moved to, and {nextsong} the one after.");
                VenueButton("Open the Set List", "Set List");
                return true;
            case CardType.DoorCount:
                Yalms(cfg, card, "Within (Yalms)", DoorCount.RangeUsual, 1, People.RangeMax);
                for (var i = 0; i < 2; i++)
                {
                    if (i > 0) Ui.Next(Ui.CheckWidth(People.SkipNames[i]));
                    var skip = People.Skips(card.Option, People.SkipKeys[i]);
                    if (!ImGui.Checkbox(People.SkipNames[i], ref skip)) continue;
                    card.Option = Swap(card.Option, [People.SkipKeys[i]], skip ? People.SkipKeys[i] : null);
                    cfg.Save();
                }
                ImGui.TextWrapped("Each player counts once a night. {visitors}, {mostatonce}, and {inside} are the numbers. No names are kept. Large crowds count low, because the game only loads so many players.");
                VenueButton("See the Count", "Door Count");
                return true;
            case CardType.SongStep:
                Choice(cfg, "Do", SetList.Keys, SetList.Names, v => card.Option = v, card.Option);
                VenueButton("Open the Set List", "Set List");
                return true;
            case CardType.Walk:
                Flag(cfg, card, "Walk", "Walks instead of running.", "Runs instead of walking.");
                return true;
        }
        return false;
    }

    private void VenueButton(string label, string tab)
    {
        if (ImGui.Button(label)) plugin.OpenVenue(tab);
    }
}
