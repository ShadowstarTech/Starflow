using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace Starflow;

public enum IpcKind
{
    // Gives an answer back.
    Function = 0,
    // Does something and gives nothing back.
    Action = 1,
    // The plugin announces it, and others listen.
    Event = 2,
}

public sealed record IpcArg(string Name, Type Type, string TypeName, bool Typeable, IReadOnlyDictionary<string, long>? Choices);

// One thing a plugin shares. Types that belong to a plugin are not kept here, because holding one would keep
// that plugin in memory after it unloads: its enums are kept as numbers with names, the rest only by name.
public sealed class IpcEntry
{
    public const int ArgsMax = 8;
    public const int ListenMax = 5;

    public string Name { get; init; } = string.Empty;
    public IpcKind Kind { get; init; }
    // Names the owner may go by, best first: the plugin's load name, its file name, then the start of the function name.
    public string[] Owners { get; init; } = [];
    public IpcArg[] Args { get; init; } = [];
    public IpcArg? Returns { get; init; }
    // False for an event Starflow can't tell the values of. Listening with the wrong ones would break the sender.
    public bool Known { get; init; } = true;

    public string Short => IpcNames.Short(Name);
    public bool Callable => Kind != IpcKind.Event && Args.Length <= ArgsMax && Array.TrueForAll(Args, a => a.Typeable);
    public bool Listenable => Known && Kind == IpcKind.Event && Args.Length <= ListenMax && Array.TrueForAll(Args, a => a.Type != typeof(object));
    public bool Reads => Kind == IpcKind.Function && IpcNames.Reads(Name);

    // (string name, bool on) -> bool
    public string Signature
    {
        get
        {
            var args = "(" + string.Join(", ", Args.Select(a => $"{a.TypeName} {a.Name}")) + ")";
            return Returns is null ? args : $"{args} -> {Returns.TypeName}";
        }
    }

    public string WhyNot => !Known ? "Starflow can't tell what this one sends, so it can't listen to it."
        : Args.Length > ArgsMax ? "Takes more values than Starflow can pass."
        : Args.FirstOrDefault(a => !a.Typeable) is { } bad ? $"Needs a {bad.TypeName}, which can't be typed on a card."
        : string.Empty;
}

// Reads Dalamud's registry of what plugins share, and calls what is in it. The registry has no public door, so it is
// read by reflection: if its shape changes, the list comes back empty and Available is false. Calls and listening go
// through Dalamud's published GetIpcSubscriber. Shapes says what an event sends when nobody listens to it yet.
// No Dalamud types here, so the tests can use a stand-in registry.
public sealed class IpcBook(Func<object?> registry, Func<string, Type[], object?> subscriber, Func<string, IpcShape?>? shapes = null)
{
    private readonly Dictionary<string, IpcEntry> found = new(StringComparer.Ordinal);
    private List<IpcEntry> all = [];
    private bool allKnown;

    public bool Available { get; private set; } = true;

    // Forgets what was read, so the next look is a fresh one.
    public void Refresh()
    {
        allKnown = false;
        found.Clear();
    }

    // Everything shared, sorted by name. Read once, then kept until Refresh.
    public IReadOnlyList<IpcEntry> All()
    {
        if (allKnown) return all;
        allKnown = true;
        var list = new List<IpcEntry>();
        if (Gates() is { } gates)
        {
            foreach (DictionaryEntry pair in gates)
            {
                if (pair.Key is not string name || pair.Value is null) continue;
                try { list.AddRange(Describe(name, pair.Value)); }
                catch (Exception) { /* one odd entry does not hide the rest */ }
            }
        }
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase) is var c && c != 0 ? c : a.Kind.CompareTo(b.Kind));
        all = list;
        return all;
    }

    // One entry by name. A name that is missing now is looked up again next time, so a plugin that just loaded is seen.
    public IpcEntry? Find(string? name, bool isEvent = false)
    {
        var text = (name ?? string.Empty).Trim();
        if (text.Length == 0) return null;
        var key = isEvent ? "event:" + text : text;
        // An event's shape comes from whoever listens, and that can change without a plugin turning on or off.
        if (!isEvent && found.TryGetValue(key, out var hit)) return hit;
        if (Gates() is not { } gates || !gates.Contains(text) || gates[text] is not { } channel) return null;
        IpcEntry? entry = null;
        try { entry = Describe(text, channel).FirstOrDefault(e => (e.Kind == IpcKind.Event) == isEvent); }
        catch (Exception) { /* not readable */ }
        if (entry is not null && !isEvent) found[key] = entry;
        return entry;
    }

    // The function that reads back what a setter sets, if the plugin shares one that fits.
    public IpcEntry? Getter(IpcEntry setter)
    {
        if (setter.Args.Length == 0) return null;
        return All().FirstOrDefault(e => IpcNames.Pairs(setter.Name, e.Name) && ReadsBack(setter, e));
    }

    // A getter takes the setter's values except the last one, and answers with the last one's type.
    public static bool ReadsBack(IpcEntry setter, IpcEntry getter)
    {
        if (getter.Kind != IpcKind.Function || getter.Returns is null || setter.Args.Length == 0) return false;
        if (getter.Args.Length != setter.Args.Length - 1) return false;
        for (var i = 0; i < getter.Args.Length; i++)
        {
            if (Core(getter.Args[i].Type) != Core(setter.Args[i].Type)) return false;
        }
        return Core(getter.Returns.Type) == Core(setter.Args[^1].Type);
    }

    public bool Invoke(IpcEntry entry, string[] args, out string answer, out string error) => Invoke(entry, args, PluginValue.Text, out answer, out error);

    // Say turns the plugin's own object into text. Null when it doesn't hold what was asked for.
    public bool Invoke(IpcEntry entry, string[] args, Func<object?, string?> say, out string answer, out string error)
    {
        answer = string.Empty;
        error = string.Empty;
        if (!entry.Callable) { error = entry.WhyNot.Length > 0 ? entry.WhyNot : "Can't be called."; return false; }
        if (args.Length != entry.Args.Length) { error = $"Needs {entry.Args.Length} values, got {args.Length}."; return false; }
        var values = new object?[args.Length];
        for (var i = 0; i < args.Length; i++)
        {
            if (PluginValue.TryParse(entry.Args[i].Type, args[i], entry.Args[i].Choices, out values[i], out var why)) continue;
            error = $"{entry.Args[i].Name}: {why}.";
            return false;
        }
        try
        {
            // The plugin's exact types, looked up for this call and let go after it. With any other type Dalamud
            // converts through JSON, whose cache would keep the plugin in memory after it unloads.
            if (Shape(entry) is not { } shape) { found.Remove(entry.Name); error = "It isn't shared any more."; return false; }
            var types = shape.GetParameters().Select(p => p.ParameterType).ToArray();
            if (types.Length != values.Length) { found.Remove(entry.Name); error = "The plugin changed what this takes. Pick it again."; return false; }
            for (var i = 0; i < types.Length; i++)
            {
                if (values[i] is { } value && Core(types[i]) is { IsEnum: true } choice) values[i] = Enum.ToObject(choice, value);
            }
            var function = entry.Kind == IpcKind.Function;
            var target = Subscriber(entry.Name, [.. types, function ? shape.ReturnType : typeof(object)], out var door);
            var result = door.GetMethod(function ? "InvokeFunc" : "InvokeAction")!.Invoke(target, values);
            if (!function) return true;
            if (say(result) is not { } said) { error = "The answer has no such part right now."; return false; }
            answer = said;
            return true;
        }
        catch (Exception ex)
        {
            found.Remove(entry.Name);
            error = Inner(ex);
            return false;
        }
    }

    // Listens to an event. Each value arrives as text. Dispose stops listening.
    public IDisposable? Listen(IpcEntry entry, Action<string[]> heard)
    {
        if (!entry.Listenable) return null;
        var types = entry.Args.Select(a => a.Type).ToArray();
        var target = Subscriber(entry.Name, [.. types, typeof(object)], out var door);
        var ear = new Ear(heard);
        var method = typeof(Ear).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .First(m => m.Name == nameof(Ear.On) && m.GetParameters().Length == types.Length);
        if (types.Length > 0) method = method.MakeGenericMethod(types);
        var subscribe = door.GetMethod("Subscribe")!;
        var handler = Delegate.CreateDelegate(subscribe.GetParameters()[0].ParameterType, ear, method);
        subscribe.Invoke(target, [handler]);
        return new Stop(() => door.GetMethod("Unsubscribe")!.Invoke(target, [handler]));
    }

    private MethodInfo? Shape(IpcEntry entry) =>
        Gates() is { } gates && gates.Contains(entry.Name) && gates[entry.Name] is { } channel
            ? (Part(channel, entry.Kind == IpcKind.Function ? "Func" : "Action") as Delegate)?.GetMethodInfo()
            : null;

    private object Subscriber(string name, Type[] types, out Type door)
    {
        var target = subscriber(name, types)
            ?? throw new InvalidOperationException("Dalamud gave no way in.");
        door = target.GetType().GetInterfaces().First(i => i.IsGenericType && i.GetMethod("InvokeFunc") is not null);
        return target;
    }

    private IDictionary? Gates()
    {
        try
        {
            var gate = registry();
            var gates = gate?.GetType().GetProperty("Gates", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(gate) as IDictionary;
            Available = gates is not null;
            return gates;
        }
        catch (Exception)
        {
            Available = false;
            return null;
        }
    }

    private static object? Part(object channel, string property) =>
        channel.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(channel);

    private IEnumerable<IpcEntry> Describe(string name, object channel)
    {
        var called = false;
        if (Part(channel, "Func") is Delegate func) { called = true; yield return Entry(name, IpcKind.Function, func); }
        if (Part(channel, "Action") is Delegate action) { called = true; yield return Entry(name, IpcKind.Action, action); }
        // An event's shape is known from a plugin that already listens to it, or else from the sender's file. Starflow's own ears don't count.
        if (Part(channel, "Subscriptions") is IEnumerable listeners)
        {
            foreach (var one in listeners)
            {
                if (one is not Delegate listener || listener.Target is Ear) continue;
                yield return Entry(name, IpcKind.Event, listener);
                yield break;
            }
        }
        // A name with nothing behind it can also be one that some plugin only asked for.
        if (called || shapes is null || IpcNames.LooksCalled(name)) yield break;
        yield return Said(name, shapes(name));
    }

    // An event as the sender's file has it.
    public static IpcEntry Said(string name, IpcShape? shape) => new()
    {
        Name = name,
        Kind = IpcKind.Event,
        Known = shape is not null,
        Owners = Owned(name, shape?.Plugin),
        Args = (shape?.Sends ?? []).Select((t, i) => Arg(EventNames.Piece(name, i), t, true)).ToArray(),
    };

    private static string[] Owned(string name, string? plugin) =>
        new[] { EventNames.Find(name)?.Plugin, plugin, IpcNames.Prefix(name) }.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static IpcEntry Entry(string name, IpcKind kind, Delegate from)
    {
        var method = from.GetMethodInfo();
        var owners = new List<string>();
        // A listener belongs to whoever is listening, so an event's owner is told from its name only.
        if (kind != IpcKind.Event)
        {
            var assembly = method.Module.Assembly;
            if (AssemblyLoadContext.GetLoadContext(assembly)?.Name is { Length: > 0 } context) owners.Add(context);
            if (assembly.GetName().Name is { Length: > 0 } file) owners.Add(file);
        }
        else if (EventNames.Find(name) is { } known) owners.Add(known.Plugin);
        owners.Add(IpcNames.Prefix(name));
        return new IpcEntry
        {
            Name = name,
            Kind = kind,
            Owners = owners.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            Args = method.GetParameters().Select((p, i) => Arg(string.IsNullOrEmpty(p.Name) ? "value" + (i + 1) : p.Name, p.ParameterType, kind == IpcKind.Event)).ToArray(),
            Returns = kind == IpcKind.Function ? Arg(string.Empty, method.ReturnType, false) : null,
        };
    }

    private static IpcArg Arg(string name, Type type, bool exact)
    {
        var shown = TypeName(type);
        // An event is passed to every listener in turn, so Starflow only listens with the very same types.
        if (exact) return new IpcArg(name, type.IsCollectible ? typeof(object) : type, shown, false, null);
        var inner = Nullable.GetUnderlyingType(type);
        var core = inner ?? type;
        if (core.IsEnum)
        {
            var number = Enum.GetUnderlyingType(core);
            var choices = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in core.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                try { choices[field.Name] = Convert.ToInt64(field.GetRawConstantValue(), CultureInfo.InvariantCulture); }
                catch (OverflowException) { /* past what a card can hold */ }
            }
            return new IpcArg(name, inner is null ? number : typeof(Nullable<>).MakeGenericType(number), shown, true, choices);
        }
        return type.IsCollectible
            ? new IpcArg(name, typeof(object), shown, false, null)
            : new IpcArg(name, type, shown, PluginValue.Typeable(type), null);
    }

    private static Type Core(Type type) => Nullable.GetUnderlyingType(type) ?? type;

    private static string Inner(Exception ex)
    {
        while (ex is TargetInvocationException && ex.InnerException is not null) ex = ex.InnerException;
        return ex.Message;
    }

    public static string TypeName(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner) return TypeName(inner) + "?";
        if (type.IsArray) return TypeName(type.GetElementType()!) + "[]";
        if (type.IsGenericType)
        {
            var args = string.Join(", ", type.GetGenericArguments().Select(TypeName));
            var name = type.Name.Split('`')[0];
            return name.StartsWith("ValueTuple", StringComparison.Ordinal) ? $"({args})" : $"{name}<{args}>";
        }
        if (type.IsEnum) return type.Name;
        return Type.GetTypeCode(type) switch
        {
            TypeCode.Boolean => "on/off",
            TypeCode.String => "text",
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal => "decimal",
            TypeCode.Char => "character",
            TypeCode.Object or TypeCode.Empty or TypeCode.DBNull or TypeCode.DateTime => type == typeof(void) ? "nothing" : type == typeof(Guid) ? "id" : type.Name,
            _ => "number",
        };
    }

    // Plain methods, one per number of values: Dalamud counts a listener's parameters, so the shape has to be exact.
    public sealed class Ear(Action<string[]> heard)
    {
        public void On() => Tell();
        public void On<T1>(T1 a) => Tell(a);
        public void On<T1, T2>(T1 a, T2 b) => Tell(a, b);
        public void On<T1, T2, T3>(T1 a, T2 b, T3 c) => Tell(a, b, c);
        public void On<T1, T2, T3, T4>(T1 a, T2 b, T3 c, T4 d) => Tell(a, b, c, d);
        public void On<T1, T2, T3, T4, T5>(T1 a, T2 b, T3 c, T4 d, T5 e) => Tell(a, b, c, d, e);

        // An error here would land in the other plugin's code, so it stops here.
        private void Tell(params object?[] values)
        {
            try { heard(Array.ConvertAll(values, PluginValue.Text)); }
            catch (Exception) { /* nothing to hand back */ }
        }
    }

    private sealed class Stop(Action stop) : IDisposable
    {
        private Action? once = stop;

        public void Dispose()
        {
            try { once?.Invoke(); }
            catch (Exception) { /* the channel is gone */ }
            once = null;
        }
    }
}
