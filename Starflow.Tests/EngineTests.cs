using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests
{
    // The engine on its own clock. What the game would do is written down instead: "bgm" is a setting, the rest are commands.
    public sealed class EngineTests
    {
        private readonly Configuration config = new() { NotifyInChat = false, PollSec = 0.15f };
        private readonly Engine engine;

        public EngineTests()
        {
            Actions.Ran.Clear();
            Actions.Followed.Clear();
            Actions.Bgm = "100";
            World.Fell = [];
            World.Name = "First One";
            engine = new Engine(config);
        }

        private static Card Card(Section section, string type, string value, int wait = 0) => new() { Section = section, Type = type, Value = value, WaitMs = wait };

        private FlowItem Flow(float toStart = 0, float toStop = 0, params Card[] cards)
        {
            var flow = new FlowItem { Name = "Test", Enabled = true, Mode = RunMode.Auto, HoldSec = toStart, LingerSec = toStop };
            flow.Cards.Add(Card(Section.When, CardType.State, "Mounted"));
            flow.Cards.AddRange(cards);
            config.Flows.Add(flow);
            return flow;
        }

        private void Run(double seconds, params string[] states)
        {
            World.Around = states;
            for (var i = 0; i < (int)Math.Round(seconds * 10); i++)
            {
                engine.Advance(TimeSpan.FromMilliseconds(100));
                engine.Tick(false);
            }
        }

        private FlowItem Lobby(string state, bool not = false)
        {
            var flow = Flow(0, 0, Card(Section.Do, CardType.Setting, "0"), Card(Section.Do, CardType.Command, "/do"), Card(Section.After, CardType.Command, "/after"));
            (flow.Cards[0].Value, flow.Cards[0].Not) = (state, not);
            return flow;
        }

        private FlowItem MountedGear()
        {
            Actions.Worn = "1. Bard";
            var flow = Flow(0, 0, Card(Section.Do, CardType.GearSet, "2. Fisher"));
            Run(2, "Mounted");
            Assert.Equal("2. Fisher", Actions.Worn);
            return flow;
        }

        [Fact]
        public void WhatALogoutLeftGoesBackAtTheNextLogin()
        {
            MountedGear();
            engine.Reset();
            Assert.Equal("2. Fisher", Actions.Worn);
            Run(Engine.TidyAfter - 1);
            Assert.Equal("2. Fisher", Actions.Worn);
            Run(3);
            Assert.Equal("1. Bard", Actions.Worn);
            Assert.Empty(config.Leftovers);
        }

        [Fact]
        public void YourOwnChangeSinceThenStays()
        {
            MountedGear();
            engine.Reset();
            Actions.Worn = "3. Weaver";
            Run(Engine.TidyAfter + 3);
            Assert.Equal("3. Weaver", Actions.Worn);
            Assert.Empty(config.Leftovers);
        }

        [Fact]
        public void AFlowThatStartsAgainStillKnowsTheFirstOne()
        {
            MountedGear();
            engine.Reset();
            Run(Engine.TidyAfter + 3, "Mounted");
            Assert.Equal("2. Fisher", Actions.Worn);
            Run(2);
            Assert.Equal("1. Bard", Actions.Worn);
            Assert.Empty(config.Leftovers);
        }

        [Fact]
        public void ACrashIsTidiedUpNextTime()
        {
            var flow = Flow(0, 0, Card(Section.Do, CardType.Setting, "0"));
            Run(2, "Mounted");
            Assert.Single(config.Leftovers);
            // The game went down here, and the flow was deleted before the next login.
            config.Flows.Remove(flow);
            var next = new Engine(config);
            World.Around = [];
            for (var i = 0; i < 130; i++)
            {
                next.Advance(TimeSpan.FromMilliseconds(100));
                next.Tick(false);
            }
            Assert.Equal("100", Actions.Bgm);
            Assert.Empty(config.Leftovers);
        }

        [Fact]
        public void NothingIsRememberedForAFlowThatKeeps()
        {
            Flow(0, 0, Card(Section.Do, CardType.Setting, "0")).OnStop = StopMode.Keep;
            Run(2, "Mounted");
            Assert.Empty(config.Leftovers);
        }

        [Fact]
        public void ClosingWithYourCharacterInPutsEverythingBack()
        {
            MountedGear();
            engine.Reset(true);
            Assert.Equal("1. Bard", Actions.Worn);
            Assert.Empty(config.Leftovers);
        }

        [Fact]
        public void ALoggedOutFlowRunsWithNoCharacterAndStopsOnceOneIsIn()
        {
            var flow = Lobby("LoggedOut");
            Run(1, "Mounted");
            Assert.False(engine.IsActive(flow.Id));

            Run(1, "LoggedOut", "CharacterSelect");
            Assert.True(engine.IsActive(flow.Id));
            Assert.Equal("0", Actions.Bgm);
            // A command needs a character, so only the setting ran.
            Assert.Equal(["bgm 0"], Actions.Ran);
            Assert.Contains("needs a character", engine.Error(flow.Cards[2].Id));

            // Between character select and the game there is no character yet.
            Run(1, "Loading");
            Assert.True(engine.IsActive(flow.Id));
            Run(1);
            Assert.False(engine.IsActive(flow.Id));
            Assert.Equal("100", Actions.Bgm);
            Assert.Contains("/after", Actions.Ran);
        }

        [Fact]
        public void OnlyFlowsThatAskForItRunLoggedOut()
        {
            // Not mounted is true at the title screen as well.
            var other = Lobby("Mounted", true);
            var not = Lobby("LoggedIn", true);
            Run(1, "LoggedOut", "TitleScreen");
            Assert.False(engine.IsActive(other.Id));
            Assert.True(engine.IsActive(not.Id));
            Assert.Contains(engine.Why(other), l => l.Contains("no character is in"));
            Run(1);
            Assert.True(engine.IsActive(other.Id));
            Assert.False(engine.IsActive(not.Id));
        }

        [Fact]
        public void LoggingOutPutsBackAndALoadingScreenDoesNot()
        {
            var flow = Lobby("LoggedIn");
            flow.Cards.Insert(2, Card(Section.Do, CardType.Wait, string.Empty, 3000));
            Run(1);
            Assert.Equal(["bgm 0"], Actions.Ran);

            // The wait keeps its length through the loading screen.
            Run(5, "Loading");
            Assert.True(engine.IsActive(flow.Id));
            Run(1);
            Assert.Equal(["bgm 0"], Actions.Ran);
            Run(2);
            Assert.Equal(["bgm 0", "/do"], Actions.Ran);

            Run(1, "LoggedOut");
            Assert.False(engine.IsActive(flow.Id));
            Assert.Equal("100", Actions.Bgm);
            Assert.DoesNotContain("/after", Actions.Ran);
        }

        [Fact]
        public void HoldToStopIgnoresAShortChange()
        {
            var flow = Flow(0, 5, Card(Section.Do, CardType.Setting, "0"), Card(Section.After, CardType.Command, "/after"));
            Run(2, "Mounted");
            Assert.Equal("0", Actions.Bgm);

            Run(3);
            Assert.True(engine.IsActive(flow.Id));
            Assert.InRange(engine.StopsIn(flow)!.Value, 1, 3);

            Run(2, "Mounted");
            Assert.Null(engine.StopsIn(flow));
            Assert.Equal(["bgm 0"], Actions.Ran);

            // The count starts over, so two short changes do not add up.
            Run(4);
            Assert.True(engine.IsActive(flow.Id));
            Run(3);
            Assert.False(engine.IsActive(flow.Id));
            Assert.Equal(["bgm 0", "/after", "bgm back to 100"], Actions.Ran);
        }

        [Fact]
        public void HoldToStartWantsItTrueTheWholeTime()
        {
            var flow = Flow(5, 0, Card(Section.Do, CardType.Command, "/do"));
            Run(4, "Mounted");
            Run(1);
            Run(4, "Mounted");
            Assert.False(engine.IsActive(flow.Id));
            Run(2, "Mounted");
            Assert.Equal(["/do"], Actions.Ran);
        }

        [Fact]
        public void UntilStopsRightAwayEvenWithHoldToStop()
        {
            var flow = Flow(0, 60, Card(Section.Do, CardType.Command, "/do"), Card(Section.Until, CardType.State, "InCombat"), Card(Section.After, CardType.Command, "/after"));
            Run(1, "Mounted");
            Run(1, "Mounted", "InCombat");
            Assert.False(engine.IsActive(flow.Id));
            Assert.Equal(["/do", "/after"], Actions.Ran);
        }

        [Fact]
        public void AWaitInDoDoesNotStopTheChecks()
        {
            Flow(0, 0, Card(Section.Do, CardType.Command, "/first"), Card(Section.Do, CardType.Wait, "", 5000), Card(Section.Do, CardType.Command, "/second"),
                Card(Section.After, CardType.Command, "/after"));
            Run(2, "Mounted");
            Run(6);
            Assert.Equal(["/first", "/after"], Actions.Ran);
        }

        [Fact]
        public void WaitUntilHoldsTheRestAndKeepsTheGaps()
        {
            var wait = Card(Section.Do, CardType.WaitUntil, "Flying", 60_000);
            Flow(0, 0, Card(Section.Do, CardType.Command, "/first"), wait, Card(Section.Do, CardType.Command, "/second"),
                Card(Section.Do, CardType.Wait, "", 2000), Card(Section.Do, CardType.Command, "/third"));
            Run(10, "Mounted");
            Assert.Equal(["/first"], Actions.Ran);
            Run(1, "Mounted", "Flying");
            Assert.Equal(["/first", "/second"], Actions.Ran);
            // The wait after it still takes its two seconds, and the state doesn't have to stay.
            Run(2, "Mounted");
            Assert.Equal(["/first", "/second", "/third"], Actions.Ran);
        }

        [Theory]
        [InlineData("", 2)]
        [InlineData(WaitUntil.Stop, 1)]
        public void WaitUntilGivesUpAfterItsLimit(string then, int ran)
        {
            var wait = Card(Section.Do, CardType.WaitUntil, "Mounted", 5000);
            (wait.Not, wait.Option) = (true, then);
            Flow(0, 0, Card(Section.Do, CardType.Command, "/first"), wait, Card(Section.Do, CardType.Command, "/second"));
            Run(4, "Mounted");
            Assert.Single(Actions.Ran);
            Run(3, "Mounted");
            Assert.Equal(ran, Actions.Ran.Count);
        }

        // ---------- only if, questions, and starting over ----------

        private static Card Do(string type, string value = "", int wait = 0) => Card(Section.Do, type, value, wait);

        [Theory]
        [InlineData(true, "/first|/yes|/always")]
        [InlineData(false, "/first|/no|/always")]
        public void OnlyIfRunsOneSideAndSkipsItsWaits(bool flying, string want)
        {
            Flow(0, 0, Do(CardType.Command, "/first"),
                Do(CardType.OnlyIf, "Flying"), Do(CardType.Command, "/yes"), Do(CardType.Wait, "", 30_000),
                Do(CardType.Otherwise), Do(CardType.Command, "/no"), Do(CardType.Wait, "", 1000),
                Do(CardType.EitherWay), Do(CardType.Command, "/always"));
            string[] states = flying ? ["Mounted", "Flying"] : ["Mounted"];
            Run(3, states);
            // The side that was skipped has a 30 second wait, which must not hold up the end.
            if (flying) { Assert.Equal(["/first", "/yes"], Actions.Ran); Run(29, states); }
            Assert.Equal(want.Split('|'), Actions.Ran);
        }

        [Fact]
        public void OnlyIfCanLookAtAValue()
        {
            var look = Do(CardType.OnlyIf, "First One | Someone");
            (look.Option, look.Extra) = (Branch.Text, "{name}");
            Flow(0, 0, look, Do(CardType.Command, "/me"), Do(CardType.OnlyIf, "Flying"), Do(CardType.Command, "/fly"));
            Run(2, "Mounted");
            Assert.Equal(["/me"], Actions.Ran);
        }

        [Fact]
        public void AQuestionHoldsTheListUntilYouPick()
        {
            var ask = Do(CardType.Ask, "Which one?");
            (ask.Extra, ask.Flag) = ("Raid | Role Play", false);
            var raid = Do(CardType.OnlyIf, "=Raid");
            (raid.Option, raid.Extra) = (Branch.Text, "{answer}");
            Flow(0, 0, ask, raid, Do(CardType.Command, "/raid"), Do(CardType.Otherwise), Do(CardType.Command, "/rp"));
            Run(5, "Mounted");
            Assert.Empty(Actions.Ran);
            var question = Assert.Single(engine.Questions);
            Assert.Equal(["Raid", "Role Play"], question.Answers);
            engine.Reply(question, "Role Play");
            Run(1, "Mounted");
            Assert.Equal(["/rp"], Actions.Ran);
            Assert.Empty(engine.Questions);
        }

        [Theory]
        [InlineData("Yes", 1)]
        [InlineData("No", 0)]
        [InlineData(null, 0)]
        public void OnlyTheFirstAnswerGoesOn(string? answer, int ran)
        {
            Flow(0, 0, Do(CardType.Ask, "Sure?", 10_000), Do(CardType.Command, "/go"));
            Run(1, "Mounted");
            if (answer is not null) engine.Reply(engine.Questions[0], answer);
            Run(12, "Mounted");
            Assert.Equal(ran, Actions.Ran.Count);
            Assert.Empty(engine.Questions);
        }

        [Theory]
        [InlineData("Yes", true)]
        [InlineData("No", false)]
        public void AValueBehindAQuestionIsNotKeptUpBeforeItsTurn(string answer, bool follows)
        {
            var keep = Do(CardType.SaveValue, "{zone}");
            (keep.Option, keep.Permanent) = ("where", true);
            Flow(0, 0, Do(CardType.Ask, "Sure?"), keep);
            Run(3, "Mounted");
            Assert.Empty(Actions.Followed);
            engine.Reply(engine.Questions[0], answer);
            Run(3, "Mounted");
            Assert.Equal(follows, Actions.Followed.Count > 0);
        }

        [Fact]
        public void AQuestionGoesAwayWithItsFlow()
        {
            Flow(0, 0, Do(CardType.Ask, "Sure?"), Do(CardType.Command, "/go"));
            Run(1, "Mounted");
            Assert.Equal(1, engine.Waiting);
            Run(1);
            Assert.Equal(0, engine.Waiting);
        }

        [Fact]
        public void DoAgainStartsOverUntilTheFlowStops()
        {
            Flow(0, 0, Do(CardType.Command, "/hop"), Do(CardType.Again, "", 5000), Do(CardType.Command, "/end"));
            Run(16, "Mounted");
            Assert.Equal(["/hop", "/hop", "/hop", "/hop"], Actions.Ran);
            Run(10);
            Assert.Equal(4, Actions.Ran.Count);
        }

        [Fact]
        public void DoAgainWithANumberGoesOnAfterTheLast()
        {
            var again = Do(CardType.Again, "", 5000);
            again.Number = 2;
            Flow(0, 0, Do(CardType.Command, "/hop"), again, Do(CardType.Command, "/end"));
            Run(30, "Mounted");
            Assert.Equal(["/hop", "/hop", "/hop", "/end"], Actions.Ran);
        }

        [Fact]
        public void DoAgainStopsAfterOneWhenRunByHand()
        {
            var flow = Flow(0, 0, Do(CardType.Command, "/hop"), Do(CardType.Again, "", 5000));
            flow.Enabled = false;
            engine.RunOnce(flow);
            Run(20);
            Assert.Equal(["/hop"], Actions.Ran);
        }

        // ---------- one card, several values ----------

        [Fact]
        public void ACardWithSeveralValuesUsesOneEachTime()
        {
            var text = Card(Section.Do, CardType.Toast, "one");
            text.More = ["two", "three"];
            var flow = Flow(0, 0, text);
            // The second roll picks from the two that weren't used last time.
            Load(1, 1);
            Run(1, "Mounted");
            Run(1);
            Run(1, "Mounted");
            Assert.Equal(["two", "three"], Actions.Ran);
            Assert.Equal("one", text.Value);
            Assert.Contains(engine.Dry(flow), l => l.Contains("one of:") && l.Contains("three"));
        }

        [Fact]
        public void ARepeatedCommandPicksEachTime()
        {
            var command = Card(Section.Do, CardType.Command, "/wave", 100);
            (command.Repeat, command.More) = (3, ["/bow"]);
            Flow(0, 0, command);
            Load(0, 1, 1);
            Run(2, "Mounted");
            Assert.Equal(["/wave", "/bow", "/bow"], Actions.Ran);
        }

        [Fact]
        public void APickedSettingHoldsUntilTheFlowStops()
        {
            var title = Card(Section.Do, CardType.Title, "Host");
            title.More = ["Guest"];
            Flow(0, 0, title);
            Load(1);
            Run(3, "Mounted");
            Assert.Equal("Guest", Actions.Titled);
        }

        // ---------- chance ----------

        // Each roll takes the next number: under the percent is a hit.
        private void Load(params int[] rolls)
        {
            var left = new Queue<int>(rolls);
            engine.Dice = _ => left.Dequeue();
        }

        private static Card Chance(int percent, int again = 0, Section section = Section.When) => new() { Section = section, Type = CardType.Chance, Number = percent, WaitMs = again };

        [Fact]
        public void ChanceRollsOnceEachTimeTheRestComesTrue()
        {
            var flow = Flow(0, 0, Chance(30), Card(Section.Do, CardType.Command, "/do"));
            Load(30, 29);
            Run(5, "Mounted");
            Assert.False(engine.IsActive(flow.Id));
            Run(1);
            Run(5, "Mounted");
            Assert.Equal(["/do"], Actions.Ran);
            Run(1);
            Assert.False(engine.IsActive(flow.Id));
        }

        [Fact]
        public void NotAChanceWaitsForARollToo()
        {
            var flow = Flow(0, 0, Chance(30), Card(Section.Do, CardType.Command, "/do"));
            flow.Cards[1].Not = true;
            flow.WhenJoin = Join.All;
            Load(80);
            Run(2);
            Assert.False(Eval.CardMatches(flow.Cards[1], engine.Last));
            Run(1, "Mounted");
            Assert.Equal(["/do"], Actions.Ran);
        }

        [Fact]
        public void AShortChangeDuringHoldToStopDoesNotRollAgain()
        {
            var flow = Flow(0, 5, Chance(30), Card(Section.Do, CardType.Command, "/do"));
            Load(0, 99);
            Run(1, "Mounted");
            Run(2);
            Run(3, "Mounted");
            Assert.True(engine.IsActive(flow.Id));
            Run(7);
            Assert.False(engine.IsActive(flow.Id));
            Run(1, "Mounted");
            Assert.False(engine.IsActive(flow.Id));
        }

        [Fact]
        public void ChanceOnItsOwnNeedsATimeToRollAgain()
        {
            var flow = Flow(0, 0, Card(Section.Do, CardType.Command, "/do"));
            flow.Cards[0] = Chance(10);
            Assert.Contains(Catalog.Missing(flow), g => g.Contains("Roll Again"));
            flow.Cards[0].WaitMs = 10_000;
            Assert.Empty(Catalog.Missing(flow));
            Load(50, 50, 5, 50);
            Run(19);
            Assert.False(engine.IsActive(flow.Id));
            Run(5);
            Assert.True(engine.IsActive(flow.Id));
            Run(10);
            Assert.False(engine.IsActive(flow.Id));
        }

        [Fact]
        public void ChanceInUntilCanEndAFlow()
        {
            var flow = Flow(0, 0, Card(Section.Do, CardType.Command, "/do"), Chance(50, 5000, Section.Until));
            Load(90, 10, 90);
            Run(4, "Mounted");
            Assert.True(engine.IsActive(flow.Id));
            Run(3, "Mounted");
            Assert.False(engine.IsActive(flow.Id));
            Run(1);
            Run(1, "Mounted");
            Assert.True(engine.IsActive(flow.Id));
        }

        [Fact]
        public void ARandomWaitStaysBetweenItsTwoTimes()
        {
            var wait = new Card { Section = Section.Do, Type = CardType.Wait, WaitMs = 1000, Number = 3000 };
            Assert.Equal("Wait 1 sec to 3 sec", wait.Label);
            Assert.Equal(1000, Timing.Wait(wait, _ => 0));
            Assert.Equal(3000, Timing.Wait(wait, n => n - 1));
            Assert.Equal(500, Timing.Wait(new Card { WaitMs = 500 }, n => n - 1));
            Assert.Equal(500, Timing.Wait(new Card { WaitMs = 500, Number = 200 }, n => n - 1));

            Flow(0, 0, wait, Card(Section.Do, CardType.Command, "/do"));
            Load(1500);
            Run(2.3, "Mounted");
            Assert.Empty(Actions.Ran);
            Run(0.6, "Mounted");
            Assert.Equal(["/do"], Actions.Ran);
        }

        [Fact]
        public void OnlyTheLastTitleOfAFlowIsKeptUp()
        {
            var (first, second) = (Card(Section.Do, CardType.Title, "One"), Card(Section.Do, CardType.Title, "Two"));
            Flow(0, 0, first, Card(Section.Do, CardType.Wait, "", 2000), second);
            Run(1, "Mounted");
            Assert.Equal("One", Actions.Titled);
            Run(5, "Mounted");
            Assert.Equal("Two", Actions.Titled);
            Run(1);
            Actions.Titled = "Mine";
            Run(1);
            Assert.Equal("Mine", Actions.Titled);
        }

        private FlowItem PointAndLaugh()
        {
            var flow = new FlowItem { Name = "Point and Laugh", Enabled = true, Mode = RunMode.Auto };
            flow.Cards.Add(new Card { Section = Section.When, Type = CardType.HealthChange, Option = "down|party-others", Number = 5 });
            flow.Cards.Add(Card(Section.Do, CardType.Toast, "{who} is down"));
            flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.PlayerAction, Option = "emote", Value = "Point", Extra = "who" });
            flow.Cards.Add(Card(Section.Do, CardType.Wait, "", 2000));
            flow.Cards.Add(new Card { Section = Section.Do, Type = CardType.PlayerAction, Option = "emote", Value = "Laugh", Extra = "who" });
            flow.Cards.Add(Card(Section.After, CardType.Command, "/echo sorry {who}"));
            config.Flows.Add(flow);
            return flow;
        }

        [Fact]
        public void AFlowRemembersWhoSetItOff()
        {
            PointAndLaugh();
            World.Fell = [new HealthLine("down", "party", "Ann Ash@Gilgamesh", 100, 1)];
            Run(1);
            // Someone else goes down while the flow is on. It stays about the first one.
            World.Fell = [new HealthLine("down", "party", "Bob Birch@Gilgamesh", 100, 0)];
            Run(3);
            World.Fell = [];
            Run(1);
            Assert.Equal(["Ann Ash is down", "Point at Ann Ash", "Laugh at Ann Ash", "/echo sorry Ann Ash"], Actions.Ran);

            // The next time is about the next one.
            Actions.Ran.Clear();
            World.Fell = [new HealthLine("down", "party", "Bob Birch@Gilgamesh", 100, 0)];
            Run(1);
            Assert.Equal(["Bob Birch is down", "Point at Bob Birch"], Actions.Ran);
        }

        [Fact]
        public void PlayerActionsWaitForTheFightToEnd()
        {
            PointAndLaugh();
            World.Fell = [new HealthLine("down", "party", "Ann Ash@Gilgamesh", 100, 1)];
            Run(4, "InCombat");
            World.Fell = [];
            Run(60, "InCombat");
            Assert.Equal(["Ann Ash is down", "/echo sorry Ann Ash"], Actions.Ran);

            Actions.Ran.Clear();
            Run(1);
            Assert.Equal(["Point at Ann Ash"], Actions.Ran);
            Run(2);
            Assert.Equal(["Point at Ann Ash", "Laugh at Ann Ash"], Actions.Ran);
            Run(10);
            Assert.Equal(2, Actions.Ran.Count);
        }

        [Fact]
        public void APieceStaysOnTopOfADesign()
        {
            Actions.Head = "own hat";
            var design = Flow(0, 0, Card(Section.Do, CardType.Glamour, "design hat"));
            var piece = Flow(0, 0, Card(Section.Do, CardType.GlamourItem, "=5"));
            Run(2, "Mounted");
            Assert.Equal("=5", Actions.Head);
            // The design goes: the piece goes on again, now over your own.
            design.Enabled = false;
            Run(2, "Mounted");
            Assert.Equal("=5", Actions.Head);
            piece.Enabled = false;
            Run(2, "Mounted");
            Assert.Equal("own hat", Actions.Head);

            // Both in one flow come off in the right order too.
            Actions.Head = "own hat";
            Flow(0, 0, Card(Section.Do, CardType.Glamour, "design hat"), Card(Section.Do, CardType.GlamourItem, "=5"));
            Run(2, "Mounted");
            Assert.Equal("=5", Actions.Head);
            Run(3);
            Assert.Equal("own hat", Actions.Head);
        }

        [Fact]
        public void GearWaitsForTheFightToEnd()
        {
            Actions.Worn = "1. Bard";
            Flow(0, 0, Card(Section.Do, CardType.GearSet, "2. Fisher"));
            // Starts in a fight: the change waits, then goes back when the flow stops.
            Run(5, "Mounted", "InCombat");
            Assert.Empty(Actions.Ran);
            Run(2, "Mounted");
            Assert.Equal(["wear 2. Fisher"], Actions.Ran);
            // Stops in a fight: putting it back waits too.
            Run(5, "InCombat");
            Assert.Single(Actions.Ran);
            Run(1);
            Assert.Equal(["wear 2. Fisher", "wear 1. Bard"], Actions.Ran);

            // Stops before the fight is over: nothing to do.
            Actions.Ran.Clear();
            Run(5, "Mounted", "InCombat");
            Run(5, "InCombat");
            Run(5);
            Assert.Empty(Actions.Ran);

            // On again before the first set is back on: that one is still what it goes back to.
            Run(2, "Mounted");
            Run(3, "InCombat");
            Run(3, "Mounted", "InCombat");
            Run(2, "Mounted");
            Run(2);
            Assert.Equal("1. Bard", Actions.Worn);
        }

        [Fact]
        public void GearOfOneCharacterStaysWithThem()
        {
            Actions.Worn = "1. Bard";
            Flow(0, 0, Card(Section.Do, CardType.GearSet, "2. Fisher"));
            Run(2, "Mounted");
            Run(3, "InCombat");
            // Logged out before the fight was over.
            engine.Reset();
            World.Name = "Second One";
            Run(Engine.TidyAfter + 3);
            Assert.Equal(["wear 2. Fisher"], Actions.Ran);

            engine.Reset();
            World.Name = "First One";
            Run(Engine.TidyAfter + 3);
            Assert.Equal(["wear 2. Fisher", "wear 1. Bard"], Actions.Ran);
        }

        [Fact]
        public void ALongFightDropsThem()
        {
            PointAndLaugh();
            World.Fell = [new HealthLine("down", "party", "Ann Ash@Gilgamesh", 100, 1)];
            Run(4, "InCombat");
            World.Fell = [];
            Run(660, "InCombat");
            Actions.Ran.Clear();
            Run(5);
            Assert.Empty(Actions.Ran);
        }

        [Fact]
        public void AFlowAboutAModeIsNotHeldByThatPause()
        {
            config.QuietInGpose = config.QuietWhenOccupied = true;
            var posing = new FlowItem { Name = "Pose", Enabled = true, Mode = RunMode.Auto };
            posing.Cards.Add(Card(Section.When, CardType.State, "GPose"));
            posing.Cards.Add(Card(Section.Do, CardType.Command, "/pose"));
            config.Flows.Add(posing);
            Flow(0, 0, Card(Section.Do, CardType.Command, "/ride"));

            // The game can call you Occupied in GPose too.
            Run(1, "GPose", "Occupied", "Mounted");
            Assert.Equal(["/pose"], Actions.Ran);
            Run(1, "Mounted");
            Assert.Equal(["/pose", "/ride"], Actions.Ran);
        }

        [Fact]
        public void AWaitKeepsItsDecimals()
        {
            Flow(0, 0, Card(Section.Do, CardType.Command, "/first"), Card(Section.Do, CardType.Wait, "", 1250), Card(Section.Do, CardType.Command, "/second"));
            Run(0.2, "Mounted");
            var started = engine.Clock;
            while (!Actions.Ran.Contains("/second") && engine.Clock - started < TimeSpan.FromSeconds(5))
            {
                engine.Advance(TimeSpan.FromMilliseconds(10));
                engine.Tick(false);
            }
            Assert.InRange((engine.Clock - started).TotalSeconds, 1.05, 1.27);
        }

        [Fact]
        public void TrueAgainDuringAfterDropsTheRestOfAfter()
        {
            var flow = Flow(0, 0, Card(Section.Do, CardType.Setting, "0"), Card(Section.After, CardType.Command, "/first"),
                Card(Section.After, CardType.Wait, "", 5000), Card(Section.After, CardType.Command, "/second"));
            Run(1, "Mounted");
            Run(2);
            Run(10, "Mounted");
            Assert.True(engine.IsActive(flow.Id));
            Assert.Equal("0", Actions.Bgm);
            Assert.DoesNotContain("/second", Actions.Ran);

            // What it was before the first start is what comes back, not what the flow set.
            Run(8);
            Assert.Contains("/second", Actions.Ran);
            Assert.Equal("100", Actions.Bgm);
        }

        [Fact]
        public void AfterFinishesWhenItStaysFalse()
        {
            Flow(0, 0, Card(Section.Do, CardType.Setting, "0"), Card(Section.After, CardType.Wait, "", 2000), Card(Section.After, CardType.Command, "/done"));
            Run(1, "Mounted");
            Run(1);
            Assert.Equal("0", Actions.Bgm);
            Run(3);
            Assert.Equal(["bgm 0", "/done", "bgm back to 100"], Actions.Ran);
        }
    }
}

// Stand-ins for the parts of Starflow that need the game.
namespace Starflow
{
    // Every quiet option is off here.
    internal sealed class Configuration
    {
        public bool Enabled = true, NotifyInChat;
        public bool QuietBetweenAreas { get; set; }
        public bool QuietInCombat { get; set; }
        public bool QuietInCutscene { get; set; }
        public bool QuietInGpose { get; set; }
        public bool QuietInDuty { get; set; }
        public bool QuietWhenDead { get; set; }
        public bool QuietWhenEmoting { get; set; }
        public bool QuietWhenOccupied { get; set; }
        public bool QuietWhenPluginBusy { get; set; }
        public bool QuietWhenTargeted { get; set; }
        public bool QuietWhenTargeting { get; set; }
        public float PollSec = 0.4f;
        public List<FlowItem> Flows = [];
        public List<string> FoldersOff = [];
        public List<string> FoldersOne = [];
        public List<string> Folders = [];
        public List<SavedValue> Saved = [];
        public List<Leftover> Leftovers = [];
        public void Save() { }
    }

    internal readonly record struct ActResult(bool Ok, string Detail, string? SlotKey = null, string? Original = null, bool NeedsConfirm = false, Func<string?>? Look = null, Card? Ask = null, string? Set = null);

    internal static class Actions
    {
        public static readonly List<string> Ran = [];
        public static string Bgm = "100";
        public static string Worn = "1. Bard";
        // One place of your look. A whole design changes it too, and taking the design off shows your own again.
        public static string Head = "own hat";

        public static ActResult Run(Card card, World world, bool confirmed = false, string by = "")
        {
            if (card.Type == CardType.Wait) return new ActResult(true, "Wait");
            if (card.Type == CardType.Title) return new ActResult(true, card.Value, Engine.SlotKey(card), string.Empty);
            if (card.Type == CardType.GearSet)
            {
                var was = Worn;
                Ran.Add("wear " + (Worn = card.Value));
                return new ActResult(true, card.Value, Engine.SlotKey(card), was);
            }
            if (card.Type is CardType.Glamour or CardType.GlamourItem)
            {
                var was = card.Type == CardType.Glamour ? "revert" : Head;
                Ran.Add("head " + (Head = card.Value));
                return new ActResult(true, card.Value, Engine.SlotKey(card), was);
            }
            if (card.Type != CardType.Setting)
            {
                Ran.Add(card.Type == CardType.PlayerAction ? $"{card.Value} at {PlayerActs.Find(card, world, out _)?.Name}" : Tokens.Fill(card.Value, world));
                return new ActResult(true, card.Value);
            }
            var before = Bgm;
            Bgm = card.Value;
            Ran.Add("bgm " + card.Value);
            return new ActResult(true, "bgm", Engine.SlotKey(card), before);
        }

        public static bool Restore(string key, string original, out string error)
        {
            error = string.Empty;
            if (key == "glamour" || Outfit.IsSlot(key))
            {
                Ran.Add("head " + (Head = key == "glamour" ? "own hat" : original));
                return true;
            }
            if (key == GearSets.Slot)
            {
                Ran.Add("wear " + (Worn = original));
                return true;
            }
            Bgm = original;
            Ran.Add("bgm back to " + original);
            return true;
        }

        public static string? Now(string key, World world) => Outfit.IsSlot(key) ? Head : key == GearSets.Slot ? Worn : key.StartsWith("setting:", StringComparison.Ordinal) ? Bgm : null;

        public static Func<string?>? LookBack(string key, string original) => null;

        public static readonly HashSet<string> Followed = [];
        public static bool Follow(Card card, World world, string by) => !Followed.Add(card.Value) && false;
        public static ActResult CountDoor(Card card, World world) => new(true, string.Empty);

        public static string Titled = "";
        public static void KeepUp(Card card, World world) => Titled = card.Value;
    }

    internal static class ChatSender
    {
        public static string Comment(string text) => text;
    }

    internal static class Bridges
    {
        public static bool SwapMoodles(IReadOnlyCollection<string> group, IReadOnlyCollection<string> wanted, out string error)
        {
            error = string.Empty;
            return true;
        }
    }

    internal static class GameWatch
    {
        public static readonly Moments Moments = new();
    }

    internal sealed class Plugin
    {
        public static readonly Plugin? Instance = null;
        public static readonly Quietly Log = new();
        public bool IsPaused => false;
        public static void Notify(string text) { }

        internal sealed class Quietly
        {
            public void Information(string text, params object?[] args) { }
            public void Warning(string text, params object?[] args) { }
        }
    }

    public sealed partial class World
    {
        internal static string[] Around = [];
        internal static List<HealthLine> Fell = [];
        internal static string Name = "First One";
        // "Loading" is a screen with no character yet.
        internal static World Capture()
        {
            var inGame = !Around.Contains("LoggedOut") && !Around.Contains("Loading");
            return new() { CharacterName = inGame ? Name : string.Empty, LoggedIn = inGame, TerritoryId = inGame ? 129u : 0u, States = inGame ? [.. Around, "LoggedIn"] : [.. Around], Health = [.. Fell] };
        }
    }
}
