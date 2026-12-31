using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Starflow;

// Reads the plain values a running plugin holds, by name, also when it shares nothing. Fields only: a property or a
// method would run the plugin's own code. Nothing is written, and nothing of the plugin is kept, because that would
// hold it in memory after it unloads. No Dalamud types, so it can be tested.
//
// A path is field names from the plugin itself, such as config/ShowBar. One that starts in a static field has its class
// in front, such as Some.Plugin.Service:Config/ShowBar. Names can survive an update, and a place in the file would not.
public static class LiveValues
{
    public const int ListMax = 5000;
    public const string Count = "Count";
    private const int DepthMax = 5;
    private const int TextMax = 300;
    private const long ScanMs = 2000;
    private const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    // The value at a path, or null when it isn't there: the plugin changed, or that part of it hasn't started yet.
    public static string? Read(object plugin, string? path)
    {
        var text = (path ?? string.Empty).Trim();
        if (text.Length == 0) return null;
        var home = plugin.GetType().Assembly;
        object? at = plugin;
        var colon = text.IndexOf(':');
        var steps = text[(colon + 1)..].Split('/');
        var first = 0;
        if (colon > 0)
        {
            if (home.GetType(text[..colon], false, true) is not { } type || !Whole(type) || !Settled(type, plugin.GetType())) return null;
            if (Find(type, steps[0], BindingFlags.Static) is not { } start || PluginSettings.IsPrivate(steps[0])) return null;
            at = start.GetValue(null);
            if (steps.Length == 1) return Plain(start.FieldType) ? Text(at) : null;
            first = 1;
        }
        for (var i = first; i < steps.Length; i++)
        {
            if (at is null || PluginSettings.IsPrivate(steps[i])) return null;
            var last = i == steps.Length - 1;
            if (last && steps[i].Equals(Count, StringComparison.OrdinalIgnoreCase) && Many(at) is { } count) return count;
            if (!Ours(at.GetType(), home) || Find(at.GetType(), steps[i], BindingFlags.Instance) is not { } field) return null;
            at = field.GetValue(at);
            if (last) return Plain(field.FieldType) || (at is not null && Plain(at.GetType())) ? Text(at) : null;
        }
        return null;
    }

    // Everything that can be read, the closest to the plugin first.
    public static List<KeyValuePair<string, string>> List(object plugin)
    {
        var home = plugin.GetType().Assembly;
        var list = new List<KeyValuePair<string, string>>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance) { plugin };
        var next = new Queue<(object At, string Path, int Depth)>();
        var clock = Stopwatch.StartNew();
        next.Enqueue((plugin, string.Empty, 0));
        Walk();
        Type[] types;
        try { types = home.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { types = ex.Types.OfType<Type>().ToArray(); }
        foreach (var type in types)
        {
            if (Full()) break;
            if (!Whole(type) || !Settled(type, plugin.GetType())) continue;
            foreach (var field in type.GetFields(Own | BindingFlags.Static)) Take(field, null, type.FullName + ":", 0);
        }
        Walk();
        return list;

        bool Full() => list.Count >= ListMax || clock.ElapsedMilliseconds > ScanMs;

        void Walk()
        {
            while (!Full() && next.TryDequeue(out var one))
                foreach (var type in Line(one.At.GetType(), home))
                    foreach (var field in type.GetFields(Own | BindingFlags.Instance)) Take(field, one.At, one.Path, one.Depth);
        }

        void Take(FieldInfo field, object? of, string path, int depth)
        {
            if (list.Count >= ListMax || !Usable(field) || Name(field) is not { } name || PluginSettings.IsPrivate(name)) return;
            object? value;
            try { value = field.GetValue(of); }
            catch (Exception) { return; }
            if (Plain(field.FieldType) || (value is not null && Plain(value.GetType())))
            {
                if (Text(value) is { } text && known.Add(path + name)) list.Add(new(path + name, text));
                return;
            }
            if (value is null) return;
            if (Many(value) is { } count)
            {
                if (known.Add(path + name + "/" + Count)) list.Add(new(path + name + "/" + Count, count));
            }
            else if (depth < DepthMax && Ours(value.GetType(), home) && (value is ValueType || seen.Add(value))) next.Enqueue((value, path + name + "/", depth + 1));
        }
    }

    // A class and what it is built on, as far as the plugin made it.
    private static IEnumerable<Type> Line(Type type, Assembly home)
    {
        for (var at = type; at is not null && at.Assembly == home; at = at.BaseType) yield return at;
    }

    private static FieldInfo? Find(Type type, string name, BindingFlags kind)
    {
        foreach (var at in Line(type, type.Assembly))
        {
            var fields = at.GetFields(Own | kind);
            var found = Array.Find(fields, f => Usable(f) && Name(f) == name) ?? Array.Find(fields, f => Usable(f) && name.Equals(Name(f), StringComparison.OrdinalIgnoreCase));
            if (found is not null) return found;
        }
        return null;
    }

    private static bool Usable(FieldInfo field) =>
        !field.IsLiteral && !field.FieldType.IsPointer && !field.FieldType.IsFunctionPointer && !field.FieldType.IsByRefLike
        && !typeof(Delegate).IsAssignableFrom(field.FieldType) && !field.IsDefined(typeof(ThreadStaticAttribute), false);

    // <Config>k__BackingField is the property Config, and <config>P is what a class was made with.
    private static string? Name(FieldInfo field)
    {
        var name = field.Name;
        if (!name.StartsWith('<')) return name.Contains('<') ? null : name;
        var end = name.IndexOf('>');
        return end > 1 && name[(end + 1)..] is "k__BackingField" or "P" ? name[1..end] : null;
    }

    // Reading a static field can start its class, which runs the plugin's code. So only a class with nothing to start,
    // or the plugin's own class, which has started for sure.
    private static bool Settled(Type type, Type plugin) =>
        type.TypeInitializer is null || (type.IsAssignableFrom(plugin) && !type.Attributes.HasFlag(TypeAttributes.BeforeFieldInit));

    private static bool Whole(Type type) => !type.ContainsGenericParameters && !type.IsEnum && !type.IsInterface && !type.Name.Contains('<');

    private static bool Ours(Type type, Assembly home) => type.Assembly == home && !type.IsEnum && !type.Name.Contains('<');

    private static bool Plain(Type type)
    {
        var core = Nullable.GetUnderlyingType(type) ?? type;
        return core.IsEnum || core == typeof(string) || core == typeof(decimal) || core == typeof(Guid) || core == typeof(DateTime)
            || core == typeof(DateTimeOffset) || core == typeof(TimeSpan) || (core.IsPrimitive && core != typeof(IntPtr) && core != typeof(UIntPtr));
    }

    // How many are in one of .NET's own lists. A list the plugin made itself would run its code.
    private static string? Many(object value)
    {
        var type = value.GetType();
        if (value is not ICollection list || (!type.IsArray && type.Assembly.GetName().Name?.StartsWith("System.", StringComparison.Ordinal) != true)) return null;
        try { return list.Count.ToString(CultureInfo.InvariantCulture); }
        catch (Exception) { return null; }
    }

    private static string? Text(object? value)
    {
        var text = PluginValue.Text(value);
        if (PluginSettings.IsSecret(text)) return null;
        return text.Length > TextMax ? text[..TextMax] : text;
    }
}
