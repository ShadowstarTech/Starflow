using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Starflow;

// Reads other plugins' saved settings files, in the background, and only the plugins that are asked for.
// Read only: Starflow does not write another plugin's file. Passwords, tokens, and the like are left out.
public sealed class PluginSettings(Func<string?> folder)
{
    private const int CheckMs = 2000;
    private const int LeavesMax = 20000;
    private const int DepthMax = 12;
    private const int FilesMax = 30;
    private const long BytesMax = 20_000_000;
    private const int ValueMax = 1000;

    private static readonly Regex Private = new(
        "password|passwd|passphrase|secret|token|webhook|api_?key|auth(?!or)|cookie|session|credential|private_?key|licen[cs]e",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly JsonDocumentOptions Loose = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 256 };

    // A name that says it holds a password, a token, or the like.
    public static bool IsPrivate(string name) => Private.IsMatch(name);
    // A webhook address lets anyone post with it, whatever its name is.
    public static bool IsSecret(string text) => text.Contains("/api/webhooks/", StringComparison.OrdinalIgnoreCase);

    private sealed class Book
    {
        public long CheckedAt;
        public volatile bool Loading;
        public string Stamp = string.Empty;
        public volatile IReadOnlyDictionary<string, string>? Values;
        public volatile IReadOnlyList<KeyValuePair<string, string>> List = [];
    }

    private readonly Dictionary<string, Book> books = new(StringComparer.OrdinalIgnoreCase);

    // The saved value at a path such as General/Enabled. Null while the file is loading, or when there is no such setting.
    public string? Read(string? plugin, string? path)
    {
        var values = Open(plugin)?.Values;
        return values is not null && values.TryGetValue((path ?? string.Empty).Trim(), out var value) ? value : null;
    }

    public IReadOnlyList<KeyValuePair<string, string>> List(string? plugin) => Open(plugin)?.List ?? [];

    public bool Loading(string? plugin) => Open(plugin) is { Values: null };

    private Book? Open(string? plugin)
    {
        var name = (plugin ?? string.Empty).Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains("..", StringComparison.Ordinal)) return null;
        if (!books.TryGetValue(name, out var book)) books[name] = book = new Book { CheckedAt = long.MinValue };
        var now = Environment.TickCount64;
        if (book.Loading || (book.CheckedAt != long.MinValue && now - book.CheckedAt < CheckMs)) return book;
        book.CheckedAt = now;
        book.Loading = true;
        Task.Run(() =>
        {
            try { Load(name, book); }
            catch (Exception) { book.Values ??= new Dictionary<string, string>(); }
            finally { book.Loading = false; }
        });
        return book;
    }

    private void Load(string name, Book book)
    {
        var files = Files(name);
        var stamp = string.Join('|', files.Select(f => $"{f.File.FullName}:{f.File.LastWriteTimeUtc.Ticks}:{f.File.Length}"));
        if (book.Values is not null && stamp == book.Stamp) return;
        var list = new List<KeyValuePair<string, string>>();
        foreach (var (file, prefix) in files)
        {
            // A file caught halfway through a save does not parse. Keep the old values and read it again next time.
            if (!TryLeaves(Text(file), prefix, list) && book.Values is not null) return;
        }
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, value) in list) values.TryAdd(path, value);
        book.List = list;
        book.Values = values;
        book.Stamp = stamp;
        return;

        static bool TryLeaves(string text, string prefix, List<KeyValuePair<string, string>> into)
        {
            try
            {
                Leaves(text, prefix, into);
                return true;
            }
            catch (JsonException) { return false; }
        }
    }

    internal List<(FileInfo File, string Prefix)> Files(string name)
    {
        var list = new List<(FileInfo, string)>();
        if (folder() is not { Length: > 0 } root) return list;
        var main = new FileInfo(Path.Combine(root, name + ".json"));
        if (main.Exists && main.Length <= BytesMax) list.Add((main, string.Empty));
        var sub = new DirectoryInfo(Path.Combine(root, name));
        if (!sub.Exists) return list;
        foreach (var file in sub.EnumerateFiles("*.json").OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Take(FilesMax))
        {
            if (file.Length <= BytesMax) list.Add((file, file.Name + "/"));
        }
        return list;
    }

    // Reads without locking, so the plugin can still save.
    internal static string Text(FileInfo file)
    {
        using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    // Every plain value in the JSON, as path and text. Public for the tests.
    public static void Leaves(string json, string prefix, List<KeyValuePair<string, string>> into)
    {
        using var doc = JsonDocument.Parse(json, Loose);
        Walk(doc.RootElement, prefix, 0, into);
    }

    private static void Walk(JsonElement node, string path, int depth, List<KeyValuePair<string, string>> into)
    {
        if (into.Count >= LeavesMax || depth > DepthMax) return;
        switch (node.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var item in node.EnumerateObject())
                {
                    if (item.Name.StartsWith('$') || IsPrivate(item.Name)) continue;
                    Step(item.Value, path + item.Name.Replace('/', '_'), depth, into);
                }
                break;
            case JsonValueKind.Array:
                // An entry with a name of its own goes by that name, so reordering the list does not move the path.
                var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in node.EnumerateArray())
                {
                    if (Name(item) is { } n) names[n] = names.GetValueOrDefault(n) + 1;
                }
                var index = 0;
                foreach (var item in node.EnumerateArray())
                {
                    var step = Name(item) is { } n && names[n] == 1 ? n : index.ToString();
                    Step(item, path + step, depth, into);
                    index++;
                }
                break;
        }
    }

    private static void Step(JsonElement value, string path, int depth, List<KeyValuePair<string, string>> into)
    {
        if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
        {
            // Json.NET wraps typed lists as {"$type": ..., "$values": [...]}.
            if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("$values", out var inner)) value = inner;
            Walk(value, path + "/", depth + 1, into);
            return;
        }
        if (into.Count >= LeavesMax) return;
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null => string.Empty,
            _ => value.GetRawText(),
        };
        if (IsSecret(text)) return;
        into.Add(new(path, text.Length > ValueMax ? text[..ValueMax] : text));
    }

    private static string? Name(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;
        foreach (var key in new[] { "Name", "name" })
        {
            if (item.TryGetProperty(key, out var name) && name.ValueKind == JsonValueKind.String && name.GetString() is { Length: > 0 and <= 60 } text)
                return text.Replace('/', '_');
        }
        return null;
    }
}
