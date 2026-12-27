using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Starflow;
using Xunit;

// Stand-ins with the same parts as the real plugins.
namespace LightlessSync.Services
{
    public sealed class PairRequestService
    {
        public readonly record struct PairRequestDisplay(Guid Id, string DisplayName);
        public List<PairRequestDisplay> Requests { get; } = [new(Guid.NewGuid(), "Ann Ash"), new(Guid.NewGuid(), "")];
        public IReadOnlyList<PairRequestDisplay> GetActiveRequests() => [.. Requests];
        public Task AcceptPairRequestAsync(PairRequestDisplay request) { Requests.Remove(request); return Task.CompletedTask; }
        public void DeclinePairRequest(PairRequestDisplay request) => Requests.Remove(request);
    }
}

namespace MareSynchronos.PlayerData.Pairs
{
    public sealed record UserData(string UID);
    public sealed record Request(UserData Requestor, string RequestorIdent);

    public sealed class Names
    {
        public string GetPendingRequestNameForIdent(string ident) => ident == "1" ? "Bob Oak" : "Unknown";
    }

    public sealed class PairInviteManager
    {
        private readonly Names _serverConfigurationManager = new();
        public List<string> Sent { get; } = [];
        public object Used => _serverConfigurationManager;
        public List<Request> GetPendingRequests() => [new(new("a"), "1"), new(new("b"), "2")];
        public void SendPairRequest(string ident) => Sent.Add("wrong one");
        public void SendPairRequest(UserData user) => Sent.Add("yes " + user.UID);
        public void SendPairRejection(UserData user) => Sent.Add("no " + user.UID);
    }
}

namespace Starflow.Tests
{
    public class SyncTests
    {
        private sealed class Host(object? part) : IServiceProvider
        {
            public IServiceProvider Services => this;
            public object? GetService(Type type) => part is not null && type.IsInstanceOfType(part) ? part : null;
        }

#pragma warning disable CS0414, IDE0052
        private sealed class Life(object? host) { private readonly object? _host = host; public object? Used => _host; }
        private sealed class Lightless(object? host) { private readonly Life _lifecycle = new(host); public object Used => _lifecycle; }
        private sealed class PlayerSync(object? host) { private readonly object? _host = host; public object? Used => _host; }
        private sealed class Changed { }

        [Fact]
        public async Task LightlessRequestsAreReadAndAnswered()
        {
            var service = new LightlessSync.Services.PairRequestService();
            var (plugin, link) = (new Lightless(new Host(service)), new LightlessLink());
            var waiting = link.Waiting(plugin);
            Assert.Equal(["Ann Ash", ""], System.Linq.Enumerable.Select(waiting, w => w.Name));
            await link.Accept(plugin, waiting[0])!;
            await link.Dismiss(plugin, waiting[1])!;
            Assert.Empty(link.Waiting(plugin));
            Assert.Null(link.Broken);
        }

        [Fact]
        public void PlayerSyncAsksThemBack()
        {
            var service = new MareSynchronos.PlayerData.Pairs.PairInviteManager();
            var (plugin, link) = (new PlayerSync(new Host(service)), new PlayerSyncLink());
            var waiting = link.Waiting(plugin);
            Assert.Equal(["Bob Oak", ""], System.Linq.Enumerable.Select(waiting, w => w.Name));
            Assert.NotNull(link.Accept(plugin, waiting[0]));
            Assert.NotNull(link.Dismiss(plugin, waiting[1]));
            Assert.Equal(["yes a", "no b"], service.Sent);
        }

        [Fact]
        public void ALinkThatDoesNotFitStopsUntilMended()
        {
            var link = new PlayerSyncLink();
            Assert.Empty(link.Waiting(new PlayerSync(null)));
            Assert.Null(link.Broken);
            Assert.Empty(link.Waiting(new Changed()));
            Assert.Contains("works differently", link.Broken);
            var fine = new PlayerSync(new Host(new MareSynchronos.PlayerData.Pairs.PairInviteManager()));
            Assert.Empty(link.Waiting(fine));
            link.Mend();
            Assert.Equal(2, link.Waiting(fine).Count);
        }

        [Fact]
        public void OnlyThePeopleYouMeantAreAnswered()
        {
            SyncAsk Ask(string name, string plugin = "lightless") => new(plugin, name, name, name);
            string Pick(Card card, SyncAsk[] waiting, params string[] friends) => string.Join(",", SyncAsks.Pick(card, waiting, friends, out var why).ConvertAll(a => a.Name)) is { Length: > 0 } got ? got : why;
            var friends = new Card { Type = CardType.PairAnswer, Detail = SyncAsks.Friends };
            Assert.Equal("Ann Ash@Gilgamesh", Pick(friends, [Ask("Ann Ash@Gilgamesh"), Ask("Bob Oak@Gilgamesh")], "Ann Ash@Gilgamesh"));
            // Same name, other world, or a world nobody can tell.
            Assert.Contains("isn't on your friend list", Pick(friends, [Ask("Ann Ash@Sargatanas")], "Ann Ash@Gilgamesh"));
            Assert.Contains("which world", Pick(friends, [Ask("Ann Ash")], "Ann Ash@Gilgamesh"));
            Assert.Contains("without a name", Pick(friends, [Ask("")], "Ann Ash@Gilgamesh"));
            Assert.Contains("isn't loaded", Pick(friends, [Ask("Ann Ash@Gilgamesh")]));

            var names = new Card { Type = CardType.PairAnswer, Detail = SyncAsks.Names, Extra = "Ann Ash | =Bob Oak@Gilgamesh", Value = "playersync" };
            Assert.Equal("Ann Ash", Pick(names, [Ask("Ann Ash", "playersync"), Ask("Bob Oak", "playersync"), Ask("Ann Ash@Gilgamesh")]));
            names.Extra = "";
            Assert.Contains("Nobody", Pick(names, [Ask("Ann Ash", "playersync")]));
            Assert.Equal(5, SyncAsks.Pick(new Card { Detail = SyncAsks.Anyone }, [Ask(""), Ask("a"), Ask("b"), Ask("c"), Ask("d"), Ask("e")], [], out _).Count);
        }

        [Fact]
        public void ANewCardStartsWithFriends()
        {
            Assert.Equal(SyncAsks.Friends, Catalog.Make(Section.Do, CardType.PairAnswer).Detail);
            Assert.Equal("Accept Pair Request from Friends", Catalog.Make(Section.Do, CardType.PairAnswer).Described);
        }
    }
}
