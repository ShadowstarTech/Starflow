using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.Gui.NamePlate;
using Dalamud.Game.Text.SeStringHandling;
using LuminaBuilder = Lumina.Text.SeStringBuilder;

namespace Starflow;

// A title on your own nameplate, drawn through Dalamud's nameplate service. Only you see it.
internal static class OwnNameplate
{
    private static SeString? text;

    public static TitleLook? Now { get; private set; }

    public static void Start() => Plugin.NamePlates.OnNamePlateUpdate += Update;

    // Set to none first, on the game's own thread, so the old title is drawn again.
    public static void Stop() => Plugin.NamePlates.OnNamePlateUpdate -= Update;

    public static void Set(TitleLook? look)
    {
        if (Now == look) return;
        text = look is null ? null : Build(look);
        Now = look;
        Redraw();
    }

    private static void Redraw()
    {
        try { Plugin.NamePlates.RequestRedraw(); }
        catch (Exception ex) { Plugin.Log.Verbose(ex, "Nameplates could not be redrawn"); }
    }

    private static SeString Build(TitleLook look)
    {
        var line = new LuminaBuilder();
        if (look.Color is { } color) line.PushColorRgba(new Vector4(color, 1));
        if (look.Glow is { } glow) line.PushEdgeColorRgba(new Vector4(glow, 1));
        line.Append(look.Text);
        if (look.Glow is not null) line.PopEdgeColor();
        if (look.Color is not null) line.PopColor();
        return SeString.Parse(line.ToArray());
    }

    private static void Update(INamePlateUpdateContext context, IReadOnlyList<INamePlateUpdateHandler> handlers)
    {
        if (Now is not { } look || text is null) return;
        try
        {
            if (Plugin.ObjectTable.LocalPlayer is not { } me) return;
            foreach (var plate in handlers)
            {
                if (plate.NamePlateKind != NamePlateKind.PlayerCharacter || plate.GameObjectId != me.GameObjectId) continue;
                plate.IsPrefixTitle = look.Above;
                plate.DisplayTitle = true;
                // Through the parts, so other plugins that color a title can still join in. The quotes come by themselves.
                plate.TitleParts.Text = text;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Verbose(ex, "Your title could not be drawn");
        }
    }
}
