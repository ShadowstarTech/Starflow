using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests;

// Invites, friends, arrivals, commendations, duties, and missed tells.
public class MomentTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 20, 0, 0, DateTimeKind.Utc);

    private static Card When(string type, string option = "", string extra = "", string value = "", int seconds = 0)
    {
        var card = Catalog.Make(Section.When, type);
        (card.Option, card.Extra, card.Value) = (option, extra, value);
        if (seconds > 0) card.Number = seconds;
        return card;
    }

    private static World Of(Moments m, DateTime at) => new() { Happened = m.Recent(at), MissedTells = m.MissedTells, MissedFrom = [.. m.MissedFrom] };

    [Fact]
    public void InviteMatchesItsSortSenderAndTime()
    {
        var m = new Moments();
        m.Add(Moments.Invited, "party", "Wind-up Friend", Now);
        var world = Of(m, Now.AddSeconds(4));
        Assert.True(Eval.CardMatches(When(CardType.Invited, "party"), world));
        Assert.True(Eval.CardMatches(When(CardType.Invited, "any"), world));
        Assert.True(Eval.CardMatches(When(CardType.Invited, "party", "wind-up friend@Siren"), world));
        Assert.False(Eval.CardMatches(When(CardType.Invited, "party", "Wind-up"), world));
        Assert.False(Eval.CardMatches(When(CardType.Invited, "duel"), world));
        Assert.False(Eval.CardMatches(When(CardType.Invited, "party", seconds: 3), world));
        Assert.Equal("Party from Wind-up Friend", Tokens.Fill("{invite} from {inviter}", world));
        Assert.Equal("Party Invite from Wind-up Friend", When(CardType.Invited, "party", "Wind-up Friend").Label);
    }

    [Fact]
    public void ArrivingIsQuietOnPluginLoadAndWaitsForTheLoadingScreen()
    {
        var m = new Moments();
        string[] Seen() => m.Recent(Now).Select(x => x.What).ToArray();
        m.At("A B@Siren", "Siren", 1, "Mist", false, Now);
        Assert.Empty(Seen());
        m.At("A B@Siren", "Siren", 2, "Goblet", true, Now);
        Assert.Empty(Seen());
        m.At("A B@Siren", "Siren", 2, "Goblet", false, Now);
        Assert.Equal(["zone"], Seen());
        m.At("A B@Siren", "Faerie", 3, "Limsa", false, Now);
        Assert.Equal(["zone", "world", "zone"], Seen());
        m.LoggedOut = true;
        m.At("C D@Siren", "Siren", 3, "Limsa", false, Now);
        Assert.Equal("login", Seen()[^1]);
        Assert.Equal(4, Seen().Length);
        Assert.True(Eval.CardMatches(When(CardType.Arrived, "login"), Of(m, Now)));
    }

    [Fact]
    public void CommendationsAddUpWithoutCountingTwice()
    {
        var m = new Moments();
        m.Commends(100, Now);
        Assert.Empty(m.Recent(Now));
        m.Add(Moments.Commended, string.Empty, string.Empty, Now);
        m.Commends(103, Now.AddSeconds(1));
        var world = Of(m, Now.AddSeconds(2));
        Assert.Equal(3, Eval.CommendsWithin(world, 10));
        Assert.True(Eval.CardMatches(When(CardType.Commended, value: ">=3"), world));
        Assert.False(Eval.CardMatches(When(CardType.Commended, value: ">=4"), world));
        Assert.False(Eval.CardMatches(When(CardType.Commended, value: "=0"), new World()));
    }

    [Fact]
    public void MissedTellsCountOnlyWhileAway()
    {
        var m = new Moments();
        m.TellFrom("Early Bird", "hi", Now);
        Assert.Equal(0, m.MissedTells);
        m.SetAway(true);
        m.TellFrom("Late Bird", "hi", Now);
        m.TellFrom("Late Bird", "hi", Now);
        m.TellFrom("Other", "hi", Now);
        Assert.True(m.SetAway(false));
        Assert.False(m.SetAway(false));
        Assert.Equal(3, m.Missed.Count);
        var world = Of(m, Now);
        Assert.Equal("3 from Late Bird, Other", Tokens.Fill("{missed} from {missedfrom}", world));
        Assert.True(Eval.CardMatches(When(CardType.MissedTells, value: ">=3"), world));
        m.SetAway(true);
        Assert.Equal(0, m.MissedTells);
    }

    [Fact]
    public void TellCardSeesTellsOnly()
    {
        var world = new World { Chat = [new ChatLine("say", "Loud One", "hi", 1, false), new ChatLine("tell", "Me", "yo", 1, true), new ChatLine("tell", "Friend", "you there?", 2, false)] };
        Assert.True(Eval.CardMatches(When(CardType.Tell), world));
        Assert.True(Eval.CardMatches(When(CardType.Tell, extra: "Friend", value: "there"), world));
        Assert.False(Eval.CardMatches(When(CardType.Tell, extra: "Loud One"), world));
        Assert.False(Eval.CardMatches(When(CardType.Tell, extra: "Me"), world));
        Assert.Equal("Friend: you there?", Tokens.Fill("{tellsender}: {tellmessage}", world));
    }

    [Fact]
    public void DutyMomentTakesAName()
    {
        var m = new Moments();
        m.Add(Moments.Duty, "pop", "Sastasha", Now);
        var world = Of(m, Now);
        Assert.True(Eval.CardMatches(When(CardType.DutyMoment, "pop", value: "sasta"), world));
        Assert.False(Eval.CardMatches(When(CardType.DutyMoment, "pop", value: "Aurum"), world));
        Assert.False(Eval.CardMatches(When(CardType.DutyMoment, "wiped"), world));
    }

    [Fact]
    public void SearchFindsWhatPeopleCallThem()
    {
        string First(string text) => Catalog.Search(Section.When, text)[0].Type;
        Assert.Equal(CardType.Tell, First("DM"));
        Assert.Equal(CardType.Arrived, First("server travel"));
        Assert.Equal(CardType.Friend, First("friend online"));
        Assert.Contains(Catalog.Search(Section.When, "ready check"), c => c.Type == CardType.Invited);
        Assert.Contains(Catalog.Search(Section.When, "party leader"), c => c.Type == CardType.PartyChange);
    }

    [Fact]
    public void AnswerWaitsForSomethingToAnswer()
    {
        Card Answer(string option, string from = "") => new() { Section = Section.Do, Type = CardType.Answer, Option = option, Extra = from };
        var m = new Moments();
        Assert.Null(Answers.Command(Answer(Answers.Join), Of(m, Now), out var why));
        Assert.Equal("No party invite is waiting.", why);
        m.Add(Moments.Invited, "party", "Friend One", Now);
        m.Add(Moments.Invited, "duel", "Other", Now);
        var world = Of(m, Now.AddSeconds(5));
        Assert.Equal("/join", Answers.Command(Answer(Answers.Join, "Friend One"), world, out _));
        Assert.Equal("/decline", Answers.Command(Answer(Answers.Decline), world, out _));
        Assert.Null(Answers.Command(Answer(Answers.Join, "Someone Else"), world, out why));
        Assert.Contains("Friend One", why);
        Assert.Null(Answers.Command(Answer(Answers.Join), Of(m, Now.AddMinutes(6)), out _));
        Assert.Null(Answers.Command(Answer(Answers.Ready), world, out _));
        m.Add(Moments.Invited, "ready", "Friend One", Now);
        Assert.Equal("/hold", Answers.Command(Answer(Answers.NotReady), Of(m, Now), out _));
        Assert.Equal("/duelswitch on", Answers.Command(Answer("duels-off"), world, out _));
        Assert.Equal(Answers.Keys.Length, Answers.Names.Length);
    }

    [Fact]
    public void PlayerNamesOnTheseCardsStayOutOfPublishedFlows()
    {
        foreach (var type in new[] { CardType.Tell, CardType.Invited, CardType.Friend, CardType.Answer })
            Assert.True(CardTable.Find(type)!.Typed.HasFlag(TypedText.Names), type);
    }
}
