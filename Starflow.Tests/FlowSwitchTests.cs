using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Starflow.Tests
{
    // Flows that look at and switch other flows, and folders with a switch.
    public sealed class FlowSwitchTests : IDisposable
    {
        private readonly Configuration config = new() { NotifyInChat = false, PollSec = 0.1f };
        private readonly Engine engine;

        public FlowSwitchTests()
        {
            Actions.Ran.Clear();
            World.Fell = [];
            engine = new Engine(config);
            FlowSwitch.FlowById = id => config.Flows.Find(f => f.Id == id);
        }

        public void Dispose() => FlowSwitch.FlowById = _ => null;

        private FlowItem Flow(string name, string when, string folder = "", params Card[] cards)
        {
            var flow = new FlowItem { Name = name, Enabled = true, Mode = RunMode.Auto, Folder = folder };
            if (when.Length > 0) flow.Cards.Add(new Card { Section = Section.When, Type = CardType.State, Value = when });
            flow.Cards.AddRange(cards);
            config.Flows.Add(flow);
            return flow;
        }

        [Fact]
        public void ATypedNameFindsAFlowOrAFolder()
        {
            var bard = Flow("Bard", "Mounted", "Music/Venue");
            var raid = Flow("Raid", "Mounted", "Raid Night");
            string? Named(string? typed) => FlowSwitch.Named(config.Flows, config.Folders, typed);
            Assert.Equal(bard.Id, Named(" bard "));
            Assert.Equal(raid.Id, Named("raid"));
            Assert.Equal(FlowSwitch.ForFolder("Raid Night"), Named("raid night"));
            Assert.Equal(FlowSwitch.ForFolder("Music/Venue"), Named("venue"));
            Assert.Equal(FlowSwitch.ForFolder("Music/Venue"), Named("music/venue"));
            Assert.Null(Named("nothing like it"));
            Assert.Null(Named(" "));
            // A flow and a folder of one name: the flow.
            Flow("Venue", "Mounted");
            Assert.Equal(config.Flows[^1].Id, Named("venue"));
        }

        private static Card Set(string target, bool on, Section section = Section.Do) => new() { Section = section, Type = CardType.FlowSet, Value = target, Flag = on };

        private void Run(double seconds, params string[] states)
        {
            World.Around = states;
            for (var i = 0; i < (int)Math.Round(seconds * 10); i++)
            {
                engine.Advance(TimeSpan.FromMilliseconds(100));
                engine.Tick(false);
            }
        }

        [Fact]
        public void AFlowTurnsAnotherOnAndPutsItBack()
        {
            var music = Flow("Music", "LoggedIn");
            music.Enabled = false;
            Flow("Raid", "InDuty", "", Set(music.Id, true));
            Run(1);
            Assert.False(engine.IsActive(music.Id));
            Run(1, "InDuty");
            Assert.True(music.Enabled && engine.IsActive(music.Id));
            Run(1);
            Assert.False(music.Enabled || engine.IsActive(music.Id));
        }

        [Fact]
        public void AFolderRestsItsFlowsAndKeepsTheirTicks()
        {
            var on = Flow("On", "LoggedIn", "Raid Night/Tanks");
            var off = Flow("Off", "LoggedIn", "Raid Night");
            off.Enabled = false;
            Run(1);
            Assert.True(engine.IsActive(on.Id));
            FlowSwitch.SetFolder(config.FoldersOff, "raid night", false);
            Run(1);
            Assert.False(engine.IsActive(on.Id));
            Assert.True(on.Enabled);
            Assert.False(off.Enabled);
            Assert.Equal("raid night", engine.RestsIn(on));
            FlowSwitch.SetFolder(config.FoldersOff, "Raid Night", true);
            Run(1);
            Assert.Empty(config.FoldersOff);
            Assert.True(engine.IsActive(on.Id));
            Assert.False(engine.IsActive(off.Id));
        }

        [Fact]
        public void ACardSwitchesAFolder()
        {
            var inside = Flow("Inside", "LoggedIn", "Raid Night");
            Flow("Quiet", "InDuty", "", Set(FlowSwitch.ForFolder("Raid Night"), false));
            Run(1);
            Assert.True(engine.IsActive(inside.Id));
            Run(1, "InDuty");
            Assert.False(engine.IsActive(inside.Id));
            Assert.Equal(["Raid Night"], config.FoldersOff);
            Run(1);
            Assert.True(engine.IsActive(inside.Id));
            Assert.Empty(config.FoldersOff);
        }

        [Fact]
        public void AFlowCanTurnItselfOffAndStaysOff()
        {
            var once = Flow("Once", "Mounted", "", new Card { Section = Section.Do, Type = CardType.Command, Value = "/wave" }, Set(FlowSwitch.Self, false));
            Run(2, "Mounted");
            Run(1);
            Run(2, "Mounted");
            Assert.False(once.Enabled);
            Assert.Equal(["/wave"], Actions.Ran);
        }

        [Fact]
        public void SwitchingOffItsOwnFolderIsNotPutBack()
        {
            Flow("Last One Out", "Mounted", "Party", Set(FlowSwitch.ForFolder("Party"), false));
            Run(3, "Mounted");
            Assert.Equal(["Party"], config.FoldersOff);
        }

        [Fact]
        public void TwoFlowsSettingEachOtherOffAreStopped()
        {
            var a = Flow("A", "LoggedIn");
            a.Enabled = false;
            var b = Flow("B", "", "", new Card { Section = Section.When, Type = CardType.FlowState, Value = "=" + a.Id, Not = true }, Set(a.Id, true));
            Run(20, "Mounted");
            Assert.Contains("setting each other off", engine.Error(b.Cards[1].Id) ?? string.Empty);
        }

        [Fact]
        public void AFlowThatFightsIsLeftAlone()
        {
            var heal = Flow("Heal", "LoggedIn", "Raid", new Card { Section = Section.Do, Type = CardType.Command, Value = "/ac Cure" });
            heal.Enabled = false;
            var by = Flow("By", "Mounted", "", Set(heal.Id, true), Set(FlowSwitch.ForFolder("Raid"), false));
            Run(1, "Mounted");
            Assert.False(heal.Enabled);
            Assert.Empty(config.FoldersOff);
            Assert.All(by.In(Section.Do), c => Assert.Contains("only you can switch it", engine.Error(c.Id) ?? string.Empty));
            // And one that watches another flow holds off on actions too.
            var watcher = Flow("Watcher", "", "", new Card { Section = Section.When, Type = CardType.FlowState, Value = "=" + by.Id }, new Card { Section = Section.Do, Type = CardType.Command, Value = "/ac Cure" });
            Assert.NotEmpty(Catalog.Missing(watcher));
        }

        [Fact]
        public void FlowStateSeesRunningAndSwitchedOn()
        {
            var target = Flow("Target", "Mounted", "Fun");
            var running = Flow("Running", "", "", new Card { Section = Section.When, Type = CardType.FlowState, Value = "=" + target.Id });
            var ready = Flow("Ready", "", "", new Card { Section = Section.When, Type = CardType.FlowState, Value = "=folder:Fun", Option = "ready" });
            Run(1);
            Assert.False(engine.IsActive(running.Id));
            Assert.True(engine.IsActive(ready.Id));
            Run(1, "Mounted");
            Assert.True(engine.IsActive(running.Id));
            Assert.Equal("Flow Target Running", running.Cards[0].Title);
            FlowSwitch.SetFolder(config.FoldersOff, "Fun", false);
            Run(1, "Mounted");
            Assert.False(engine.IsActive(running.Id) || engine.IsActive(ready.Id));
        }

        [Fact]
        public void TryingAFlowRunsItForAMinute()
        {
            var flow = Flow("Try Me", "Mounted", "", new Card { Section = Section.Do, Type = CardType.Command, Value = "/wave" }, new Card { Section = Section.After, Type = CardType.Command, Value = "/bow" });
            (flow.Enabled, flow.Mode, flow.HoldSec, flow.CooldownSec) = (false, RunMode.Ask, 30, 300);
            Run(1);
            engine.Try(flow);
            Run(1);
            Assert.True(engine.IsActive(flow.Id));
            Assert.InRange(engine.TryLeft(flow.Id), 58, 60);
            Run(60);
            Assert.False(engine.IsActive(flow.Id));
            Assert.Equal(["/wave", "/bow"], Actions.Ran);
            // Stop ends it early, and it doesn't come straight back.
            engine.Try(flow);
            Run(1);
            engine.Stop(flow, true);
            Run(5);
            Assert.Equal(["/wave", "/bow", "/wave", "/bow"], Actions.Ran);
        }

        [Fact]
        public void PretendingACardIsTrue()
        {
            var flow = Flow("Rain", "Mounted", "", new Card { Section = Section.Do, Type = CardType.Command, Value = "/wave" });
            flow.Cards[0].Not = true;
            Run(1, "Mounted");
            engine.Pretend(flow.Cards[0]);
            Run(5, "Mounted");
            Assert.True(engine.IsActive(flow.Id));
            Run(60, "Mounted");
            Assert.False(engine.IsActive(flow.Id));
            engine.Pretend(flow.Cards[0]);
            engine.Pretend(flow.Cards[0]);
            Assert.Equal(0, engine.PretendLeft(flow.Cards[0].Id));
        }

        [Fact]
        public void LoggingOutPutsTheSwitchesBack()
        {
            var music = Flow("Music", "LoggedIn");
            music.Enabled = false;
            Flow("Raid", "InDuty", "", Set(music.Id, true));
            Run(1, "InDuty");
            Assert.True(music.Enabled);
            engine.Reset();
            Assert.False(music.Enabled);
        }

        [Fact]
        public void ImportedFlowsKeepPointingAtEachOther()
        {
            var a = new FlowItem { Name = "A" };
            var b = new FlowItem { Name = "B", Cards = [Set(a.Id, true), new Card { Section = Section.When, Type = CardType.FlowState, Value = $"={a.Id} | =folder:Fun | =gone" }, Set(FlowSwitch.Self, false)] };
            var old = a.Id;
            FlowSwitch.Renew([a, b]);
            Assert.NotEqual(old, a.Id);
            Assert.Equal(a.Id, b.Cards[0].Value);
            Assert.Equal($"={a.Id} | =folder:Fun | =gone", b.Cards[1].Value);
            Assert.Equal(FlowSwitch.Self, b.Cards[2].Value);
        }

        [Fact]
        public void MovingAFolderTakesItsSwitchAndCardsAlong()
        {
            var flows = new List<FlowItem> { new() { Name = "In", Folder = "Raid/Tanks" }, new() { Name = "Out", Cards = [Set("folder:Raid", false), Set("folder:Raid/Tanks", false)] } };
            List<string> folders = ["Raid", "Raid/Tanks", "Fun"], off = ["Raid/Tanks"];
            Assert.True(FlowSwitch.Repath(flows, folders, off, "Raid", "Night/Savage"));
            Assert.Equal("Night/Savage/Tanks", flows[0].Folder);
            Assert.Equal(["Night/Savage/Tanks"], off);
            Assert.Equal(["folder:Night/Savage", "folder:Night/Savage/Tanks"], flows[1].Cards.Select(c => c.Value));
            Assert.Equal(["Night/Savage", "Night/Savage/Tanks", "Fun"], folders);
            Assert.False(FlowSwitch.Repath(flows, folders, off, "Night", "Night/Savage"));

            FlowSwitch.Remove(flows, folders, off, "Night/Savage");
            Assert.Equal("Night/Tanks", flows[0].Folder);
            Assert.Equal(["Night/Tanks"], off);
        }

        [Fact]
        public void SwitchesAreRememberedPerCharacter()
        {
            var flows = new List<FlowItem> { new() { Name = "In", Folder = "Raid", Enabled = true } };
            List<string> off = [];
            var saved = FlowSwitch.Switches(flows, [], off);
            FlowSwitch.SetFolder(off, "Raid", false);
            flows[0].Enabled = false;
            Assert.Equal(2, FlowSwitch.Put(saved, flows, [], off));
            Assert.True(flows[0].Enabled);
            Assert.Empty(off);
        }
    }
}
