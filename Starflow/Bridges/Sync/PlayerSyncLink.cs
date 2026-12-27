using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Starflow;

// PlayerSync. Accepting there means asking the same person back, which is also what its own Accept button does.
public sealed class PlayerSyncLink : SyncLink
{
    // What it calls someone it can't name.
    private const string Unknown = "Unknown";

    public override string Key => "playersync";
    public override string Label => "PlayerSync";
    public override string Plugin => "MareSempiterne";

    protected override object? Service(object plugin) => FromHost(Part(plugin, "_host"), plugin, "MareSynchronos.PlayerData.Pairs.PairInviteManager");

    protected override IReadOnlyList<SyncAsk> Read(object service)
    {
        var names = Part(service, "_serverConfigurationManager")!;
        return ((IEnumerable)Call(service, "GetPendingRequests")!).Cast<object>().Select(r =>
        {
            var name = Word(r, "RequestorIdent") is { Length: > 0 } ident ? Call(names, "GetPendingRequestNameForIdent", ident) as string : null;
            return new SyncAsk(Key, Word(Part(r, "Requestor")!, "UID"), name is null or Unknown ? string.Empty : name, r);
        }).ToList();
    }

    protected override Task Yes(object service, SyncAsk ask) => Tell(service, "SendPairRequest", ask);

    protected override Task No(object service, SyncAsk ask) => Tell(service, "SendPairRejection", ask);

    private static Task Tell(object service, string how, SyncAsk ask)
    {
        Call(service, how, Part(ask.Raw, "Requestor")!);
        return Task.CompletedTask;
    }
}
