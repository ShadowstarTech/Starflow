using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Starflow;

// Lightless Sync. It has a list of requests with an accept of its own.
public sealed class LightlessLink : SyncLink
{
    public override string Key => "lightless";
    public override string Label => "Lightless Sync";
    public override string Plugin => "LightlessSync";

    protected override object? Service(object plugin) =>
        Part(plugin, "_lifecycle") is { } life ? FromHost(Part(life, "_host"), plugin, "LightlessSync.Services.PairRequestService") : null;

    protected override IReadOnlyList<SyncAsk> Read(object service) =>
        ((IEnumerable)Call(service, "GetActiveRequests")!).Cast<object>().Select(r => new SyncAsk(Key, Word(r, "Id"), Word(r, "DisplayName"), r)).ToList();

    protected override Task Yes(object service, SyncAsk ask) => (Task)Call(service, "AcceptPairRequestAsync", ask.Raw)!;

    protected override Task No(object service, SyncAsk ask)
    {
        Call(service, "DeclinePairRequest", ask.Raw);
        return Task.CompletedTask;
    }
}
