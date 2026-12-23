using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace Starflow;

// Big text across the upper part of the screen, one at a time, in the game's own font. Clicks go through it.
internal static class Banner
{
    private const int MaxWaiting = 4;
    private const float FadeSec = 0.35f;
    private static readonly Queue<(string Text, Vector4 Color, float Sec)> waiting = [];
    private static (string Text, Vector4 Color, float Sec)? shown;
    private static DateTime since;
    private static IFontHandle? font;

    public static void Show(string text, string color, int seconds)
    {
        if (waiting.Count >= MaxWaiting) return;
        if (text.Length > 120) text = text[..117] + "...";
        waiting.Enqueue((text.Replace('\n', ' '), ColorOf(color), Math.Clamp(seconds <= 0 ? 4 : seconds, 1, 30)));
    }

    public static void Draw()
    {
        if (shown is null)
        {
            if (waiting.Count == 0) return;
            shown = waiting.Dequeue();
            since = DateTime.UtcNow;
        }
        var (text, color, seconds) = shown.Value;
        var age = (float)(DateTime.UtcNow - since).TotalSeconds;
        if (age >= seconds)
        {
            shown = null;
            return;
        }
        font ??= Plugin.PluginInterface.UiBuilder.FontAtlas.NewGameFontHandle(new GameFontStyle(GameFontFamilyAndSize.Axis36));
        var alpha = Math.Clamp(Math.Min(age, seconds - age) / FadeSec, 0f, 1f);
        if (font.Available)
        {
            using (font.Push()) Paint(text, color, alpha);
        }
        else Paint(text, color, alpha);
    }

    private static void Paint(string text, Vector4 color, float alpha)
    {
        var screen = ImGuiHelpers.MainViewport;
        var size = ImGui.GetFontSize() * 1.25f;
        var wide = ImGui.CalcTextSize(text) * 1.25f;
        // Long text shrinks to fit rather than running off the sides.
        var fit = Math.Min(1f, screen.Size.X * 0.9f / Math.Max(1f, wide.X));
        size *= fit;
        wide *= fit;
        var at = screen.Pos + new Vector2((screen.Size.X - wide.X) / 2, screen.Size.Y * 0.24f);
        var draw = ImGui.GetForegroundDrawList(screen);
        var pad = new Vector2(size * 0.9f, size * 0.35f);
        var mid = ImGui.GetColorU32(new Vector4(0, 0, 0, 0.55f * alpha));
        var edge = ImGui.GetColorU32(new Vector4(0, 0, 0, 0));
        var (min, max) = (at - pad, at + wide + pad);
        var center = (min.X + max.X) / 2;
        draw.AddRectFilledMultiColor(min, new Vector2(center, max.Y), edge, mid, mid, edge);
        draw.AddRectFilledMultiColor(new Vector2(center, min.Y), max, mid, edge, edge, mid);
        var face = ImGui.GetFont();
        var shadow = ImGui.GetColorU32(new Vector4(0, 0, 0, 0.9f * alpha));
        draw.AddText(face, size, at + new Vector2(2, 2), shadow, text);
        draw.AddText(face, size, at, ImGui.GetColorU32(color with { W = alpha }), text);
    }

    public static void Stop()
    {
        waiting.Clear();
        shown = null;
        font?.Dispose();
        font = null;
    }

    private static Vector4 ColorOf(string? name) => name switch
    {
        "white" => new(1, 1, 1, 1),
        "teal" => new(0.45f, 0.95f, 0.85f, 1),
        "red" => new(1, 0.45f, 0.4f, 1),
        "violet" => new(0.8f, 0.65f, 1, 1),
        _ => new(1, 0.86f, 0.5f, 1),
    };
}
