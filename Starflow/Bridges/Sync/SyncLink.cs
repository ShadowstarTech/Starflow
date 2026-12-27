using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Starflow;

// Someone who asked to pair with you. Name can be blank: the sync plugin doesn't always know it. Raw is the plugin's own object.
public sealed record SyncAsk(string Plugin, string Id, string Name, object Raw);

// A link into one sync plugin. None of them shares its pair requests, so a link reaches into the plugin itself, and that
// only works with versions it knows. It looks for every part before it uses any, and when one is missing it stops for good.
// To add a plugin, add a file here and a line in Bridges.Sync.cs. No Dalamud types, so it can be tested.
public abstract class SyncLink
{
    // For cards, such as "lightless".
    public abstract string Key { get; }
    public abstract string Label { get; }
    // Its internal name.
    public abstract string Plugin { get; }

    // Why this link stopped, or null while it works.
    public string? Broken { get; private set; }

    // Who is waiting. Empty while the plugin is still starting. plugin is its running instance.
    public IReadOnlyList<SyncAsk> Waiting(object plugin) => Try(plugin, () => Service(plugin) is { } service ? Read(service) : []) ?? [];

    // Null when it could not be tried.
    public Task? Accept(object plugin, SyncAsk ask) => Try(plugin, () => Service(plugin) is { } service ? Yes(service, ask) : null);
    public Task? Dismiss(object plugin, SyncAsk ask) => Try(plugin, () => Service(plugin) is { } service ? No(service, ask) : null);

    // A new version may fit again.
    public void Mend() => Broken = null;

    // The part of the plugin that holds its requests, or null while it is not there yet.
    protected abstract object? Service(object plugin);
    protected abstract IReadOnlyList<SyncAsk> Read(object service);
    protected abstract Task Yes(object service, SyncAsk ask);
    protected abstract Task No(object service, SyncAsk ask);

    private T? Try<T>(object plugin, Func<T?> act) where T : class
    {
        if (Broken is not null) return null;
        try { return act(); }
        catch (Exception ex)
        {
            // It is just closing down.
            if ((ex as TargetInvocationException)?.InnerException is ObjectDisposedException || ex is ObjectDisposedException) return null;
            Broken = $"{Label} {plugin.GetType().Assembly.GetName().Version} works differently from what Starflow knows, so this is off until one of them updates.";
            return null;
        }
    }

    // ---------- reaching in ----------

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    protected static object? Part(object of, string name)
    {
        for (var type = of.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetField(name, Any | BindingFlags.DeclaredOnly) is { } field) return field.GetValue(of);
            if (type.GetProperty(name, Any | BindingFlags.DeclaredOnly) is { } property) return property.GetValue(of);
        }
        throw new MissingMemberException(of.GetType().Name, name);
    }

    protected static string Word(object of, string name) => Part(of, name)?.ToString() ?? string.Empty;

    protected static object? Call(object of, string name, params object[] with)
    {
        var found = of.GetType().GetMethods(Any).Where(m => m.Name == name && m.GetParameters() is var p && p.Length == with.Length
            && p.Select((x, i) => x.ParameterType.IsInstanceOfType(with[i])).All(fits => fits)).ToList();
        return found.Count == 1 ? found[0].Invoke(of, with) : throw new MissingMethodException(of.GetType().Name, name);
    }

    // Plugins built on a host keep their parts in it.
    protected static object? FromHost(object? host, object plugin, string type)
    {
        if (host is null || Part(host, "Services") is not IServiceProvider services) return null;
        var wanted = plugin.GetType().Assembly.GetType(type) ?? throw new TypeLoadException(type);
        return services.GetService(wanted) ?? throw new MissingMemberException(type);
    }
}
