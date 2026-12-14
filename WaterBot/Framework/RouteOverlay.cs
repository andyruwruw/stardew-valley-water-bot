using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Draws a planned route over the world: a line through the standing spots in walking order, each
/// spot, the tiles each use waters, and refill stops with the water they aim at. The next stop is
/// drawn stronger than the rest.
/// </summary>
internal static class RouteOverlay
{
    private const int LineThickness = 4;
    private const float NextAlpha = 0.6f;
    private const float LaterAlpha = 0.3f;

    private static readonly Color PathColor = Color.White;
    private static readonly Color StandColor = Color.Gold;
    private static readonly Color WaterColor = Color.DeepSkyBlue;
    private static readonly Color RefillColor = Color.MediumSpringGreen;

    /// <summary>Draw the stops in order, with the path starting at the farmer.</summary>
    public static void Draw(SpriteBatch batch, Farmer farmer, IEnumerable<WateringAction> stops)
    {
        var from = farmer.getStandingPosition();
        bool next = true;

        foreach (var stop in stops)
        {
            float alpha = next ? NextAlpha : LaterAlpha;
            var targetColor = stop.Type == WateringAction.ActionType.Refill ? RefillColor : WaterColor;

            foreach (var tile in stop.Targets)
                FillTile(batch, tile, targetColor * alpha);
            FillTile(batch, stop.StandPosition, StandColor * alpha);

            var to = TileCenter(stop.StandPosition);
            DrawLine(batch, from, to, PathColor * alpha);
            from = to;
            next = false;
        }
    }

    private static Vector2 TileCenter(Point tile) => new((tile.X + 0.5f) * Game1.tileSize, (tile.Y + 0.5f) * Game1.tileSize);

    private static void FillTile(SpriteBatch batch, Point tile, Color color)
    {
        var screen = Game1.GlobalToLocal(Game1.viewport, new Vector2(tile.X * Game1.tileSize, tile.Y * Game1.tileSize));
        batch.Draw(Game1.staminaRect, new Rectangle((int)screen.X + 2, (int)screen.Y + 2, Game1.tileSize - 4, Game1.tileSize - 4), color);
    }

    private static void DrawLine(SpriteBatch batch, Vector2 from, Vector2 to, Color color)
    {
        var start = Game1.GlobalToLocal(Game1.viewport, from);
        var delta = to - from;
        float angle = (float)Math.Atan2(delta.Y, delta.X);
        batch.Draw(Game1.staminaRect, start, null, color, angle, new Vector2(0f, 0.5f), new Vector2(delta.Length(), LineThickness), SpriteEffects.None, 1f);
    }
}
