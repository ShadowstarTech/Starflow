using System;

namespace Starflow;

// What the Answer card sends. Each one is the game's own text command, and each waits for something to answer.
// Nothing here starts a duty, spends anything, or trades.
public static class Answers
{
    public const string Join = "join";
    public const string Decline = "decline";
    public const string Ready = "ready";
    public const string NotReady = "not-ready";

    public static readonly string[] Keys = [Join, Decline, Ready, NotReady, "duels-off", "duels-on", "novice-off", "novice-on"];
    public static readonly string[] Names = ["Accept the Party Invite", "Decline the Party Invite", "Ready Check: Ready", "Ready Check: Not Ready",
        "Refuse Duels", "Allow Duels", "Refuse Novice Network Invites", "Allow Novice Network Invites"];

    public static bool TakesNames(string? option) => option is Join or Decline;

    public static string Name(string? option) => Array.IndexOf(Keys, (option ?? string.Empty).Trim()) is >= 0 and var i ? Names[i] : Names[0];

    // The command to send, or null and the reason there is nothing to answer.
    public static string? Command(Card card, World world, out string why)
    {
        why = string.Empty;
        switch (card.Option)
        {
            case Join or Decline:
                if (world.Last(Moments.Invited, "party") is not { AgeSec: <= 300 } invite) { why = "No party invite is waiting."; return null; }
                if (!string.IsNullOrWhiteSpace(card.Extra) && !Eval.Sender(invite.Who, card.Extra)) { why = $"The invite is from {(invite.Who.Length > 0 ? invite.Who : "someone")}, who is not on this card."; return null; }
                return card.Option == Join ? "/join" : "/decline";
            case Ready or NotReady:
                if (world.Last(Moments.Invited, "ready") is not { AgeSec: <= 60 }) { why = "No ready check is waiting."; return null; }
                return card.Option == Ready ? "/ready" : "/hold";
            // The game words these two the other way around: duelswitch on refuses, invitation on allows.
            case "duels-off": return "/duelswitch on";
            case "duels-on": return "/duelswitch off";
            case "novice-off": return "/novicenetworkinvitation off";
            case "novice-on": return "/novicenetworkinvitation on";
            default: why = "Pick what to answer."; return null;
        }
    }
}
