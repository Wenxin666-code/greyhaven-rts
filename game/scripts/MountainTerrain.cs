using Godot;
using Greyhaven;
using System;

internal sealed partial class TerrainMesh
{
    // Keep the same tile atlas and cliff palette as the foothills. Only the
    // local change in elevation contributes to the shading, never absolute height.
    private static Color RidgeTint(RiverbendMap.Cell cell, float north, float east, float south, float west)
    {
        float sun = Math.Clamp(.9f + (east-west)*.19f - (north-south)*.09f, .64f, 1.11f);
        var tint = cell.Ground == RiverbendMap.Surface.Meadow ? Colors[0] : new Color("#a09585");
        return tint * (sun + .005f*(cell.Variation%11));
    }
}
