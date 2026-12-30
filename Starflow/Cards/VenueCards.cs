using System;
using static Starflow.CardTable;

namespace Starflow;

// When and Do: for venues, hosts, and bards. The lists behind them are in the Venue window.
internal static class VenueCards
{
    public const string Group = "Venue";

    public static readonly CardInfo[] All =
    [
        CardInfo.When(CardType.Opening, "Opening Hours", "Open, opening or closing soon, or closed", Group) with
        {
            Find = "venue hours time schedule",
            BlankOk = true,
            Start = c => { c.Option = OpenHours.Open; c.Number = OpenHours.SoonUsual; },
            Match = (w, c, _) => OpenHours.Is(w.Venue.Hours, w.Now, c.Option, OpenHours.Minutes(c)),
            Chip = c => HappenedCards.Name(OpenHours.Keys, OpenHours.Names, c.Option) + (c.Option is OpenHours.Soon or OpenHours.Closing ? $", within {OpenHours.Minutes(c)} min" : string.Empty),
            Now = (w, _) => Or(OpenHours.Say(w.Venue.Hours, w.Now), "no hours set yet"),
        },
        CardInfo.When(CardType.GreetOnce, "Greet Once", "Someone close by, once a night for each", Group) with
        {
            Find = "welcome hello guest visitor regular arrive",
            BlankOk = true,
            Reactive = true,
            Start = c => { c.Option = "any|anyone"; c.Number = Greets.RangeUsual; c.WaitMs = Greets.StaysUsual * 1000; },
            Match = (w, c, _) => VenueBook.Greeted.Next(w, c) is not null,
            About = (w, c) => VenueBook.Greeted.Next(w, c),
            Chip = c => $"Greet {(c.Permanent || Blank(c.Extra) ? People.Name(People.WhoKeys, People.WhoNames, People.Pick(c.Option, People.WhoKeys)) : Names(c))} within {People.Range(c, Greets.RangeUsual)} yalms",
            Now = (w, c) => VenueBook.Greeted.Next(w, c) is { } who ? Subject.Name(who) : "nobody new close by",
            Typed = TypedText.Names,
        },
        CardInfo.When(CardType.DoorIs, "Door Count Reached", "How many came by, or are here now", Group) with
        {
            Find = "venue visitors guests crowd",
            Start = c => { c.Option = "came"; c.Value = ">=50"; },
            Match = (_, c, v) => Starflow.Match.Number(VenueBook.Door.Of(c.Option), v),
            Gap = c => NeedsValue(c, "count"),
            Chip = c => $"{HappenedCards.Name(DoorCount.Keys, DoorCount.Names, c.Option)} {NumberRule.Say(Or(c.Value, ">=1"))}",
            Now = (_, _) => $"{VenueBook.Door.Came} came by, {VenueBook.Door.Most} at most, {VenueBook.Door.Inside} here now",
        },
        CardInfo.When(CardType.SongChange, "Song Change", "Your set list moved to another song", Group) with
        {
            Find = "bard music perform set list next",
            BlankOk = true,
            Start = c => c.Number = 5,
            Match = (w, c, _) => w.Venue.Songs.On && (w.Now.ToUniversalTime() - w.Venue.Songs.Changed).TotalSeconds is var ago && ago >= 0 && ago <= (c.Number <= 0 ? 5 : c.Number),
            Chip = _ => "Song Change",
            Now = (w, _) => w.Venue.Songs.Say(w.Now),
        },

        CardInfo.Do(CardType.DoorCount, "Door Count", "Counts visitors while the flow is on", Group) with
        {
            Find = "venue guests how many people",
            BlankOk = true,
            Start = c => c.Number = DoorCount.RangeUsual,
            Chip = c => $"Count Visitors within {People.Range(c, DoorCount.RangeUsual)} yalms",
        },
        CardInfo.Do(CardType.SongStep, "Set List", "Next song, start, or end the set", Group) with
        {
            Find = "bard music perform song",
            BlankOk = true,
            Start = c => c.Option = SetList.Next,
            Chip = c => HappenedCards.Name(SetList.Keys, SetList.Names, c.Option),
        },
        CardInfo.Do(CardType.Walk, "Walk or Run", "Switches walking on or off", "Status") with
        {
            Find = "slow walking running rp",
            BlankOk = true,
            Chip = c => c.Flag ? "Walk" : "Run",
            Slotted = _ => true,
        },
    ];
}
