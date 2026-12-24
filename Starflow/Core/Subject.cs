namespace Starflow;

// The player a flow is about: whoever set off its When. The engine remembers them from the start of the flow until it
// starts again, for {who} and for "Whoever Set Off This Flow".
public static class Subject
{
    // Name@World, or the name alone. Blank when none of the When cards that are true is about a player.
    public static string Of(FlowItem flow, World world)
    {
        foreach (var card in flow.Active(Section.When))
        {
            if (card.Not || CardTable.Find(card.Type)?.About is not { } about || !Eval.CardMatches(card, world)) continue;
            if (about(world, card) is { Length: > 0 } who) return who;
        }
        return string.Empty;
    }

    public static string Name(string about) => about.Split('@')[0];
}
