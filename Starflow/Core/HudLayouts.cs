using System;

namespace Starflow;

// The game's four HUD layouts. No Dalamud types, so it can be tested.
public static class HudLayouts
{
    // What the engine keeps the old layout under.
    public const string Slot = "hud-layout";
    public const int Most = 4;
    public static readonly string[] Names = ["HUD Layout 1", "HUD Layout 2", "HUD Layout 3", "HUD Layout 4"];

    public static int Of(Card card) => Math.Clamp(card.Number, 1, Most);
}
