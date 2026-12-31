using StardewValley;
using StardewValley.Tools;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Encapsulates watering can tool logic.
/// Uses the game's real animation system (<see cref="FarmerSprite.animateOnce"/>)
/// with <see cref="Farmer.toolOverrideFunction"/> to aim each use at an exact tile
/// while playing the full 4-frame watering animation.
/// </summary>
internal static class WateringAnimator
{
    /// <summary>Watering frames by facing direction (up, right, down, left); also the charging pose.</summary>
    private static readonly int[] WateringAnimIndices = { 180, 172, 164, 188 };

    /// <summary>Face the use's direction and take the charging pose, as the game does when the use button is held.</summary>
    public static void BeginCharge(Farmer farmer, Placement use)
    {
        if (farmer.CurrentTool is not WateringCan wateringCan)
            return;

        farmer.Halt();
        farmer.FacingDirection = (int)use.Facing;
        farmer.UsingTool = true;
        farmer.CanMove = false;
        farmer.toolPower.Value = 0;
        wateringCan.Update(farmer.FacingDirection, 0, farmer);
        farmer.FarmerSprite.setCurrentFrame(WateringAnimIndices[farmer.FacingDirection]);
    }

    /// <summary>Raise the charge one level at a time, which plays the game's charge sound, glow, and jitter.</summary>
    public static void ChargeTo(Farmer farmer, int level)
    {
        while (farmer.toolPower.Value < level)
            farmer.toolPowerIncrease();
    }

    /// <summary>
    /// Play the watering animation for a planned use. The animation's <see cref="Farmer.useTool"/>
    /// callback runs <see cref="WateringCan.DoFunction"/> aimed at the use's tile at the use's
    /// charge level. <c>DoFunction</c> reads <see cref="Farmer.toolPower"/> rather than its power
    /// argument, so the level is set right before it and cleared right after; otherwise a charge
    /// left over from the player would water a charged shape. The animation completes when
    /// <see cref="Farmer.canMoveNow"/> fires (about 675 ms at vanilla speed), which sets
    /// <see cref="Farmer.UsingTool"/> to false.
    /// </summary>
    public static void Use(Farmer farmer, Placement use, UseTiming timing)
    {
        if (farmer.CurrentTool is not WateringCan wateringCan)
        {
            Logger.Warn("WateringAnimator: player is not holding a watering can.");
            return;
        }

        farmer.FacingDirection = (int)use.Facing;
        farmer.Halt();
        farmer.UsingTool = true;
        farmer.CanMove = false;
        wateringCan.Update(farmer.FacingDirection, 0, farmer);

        int pixelX = use.Aim.X * 64;
        int pixelY = use.Aim.Y * 64;
        int level = use.Level;
        farmer.toolOverrideFunction = who =>
        {
            who.toolOverrideFunction = null;
            who.toolPower.Value = level;
            wateringCan.DoFunction(who.currentLocation, pixelX, pixelY, level, who);
            who.toolPower.Value = 0;
        };

        farmer.FarmerSprite.animateOnce(WateringAnimIndices[farmer.FacingDirection], 125f, 3);
        ScaleAnimation(farmer.FarmerSprite, timing.AnimationScale);
    }

    /// <summary>
    /// Whether the watering animation has finished playing.
    /// <see cref="Farmer.canMoveNow"/> sets <see cref="Farmer.UsingTool"/> to false
    /// at the end of the animation's final frame.
    /// </summary>
    public static bool IsAnimationComplete(Farmer farmer)
    {
        return !farmer.UsingTool;
    }

    /// <summary>
    /// Reset the farmer's tool-use state so they can move freely.
    /// Call this before starting PathFindController movement or on bot stop.
    /// </summary>
    /// <param name="farmer">The farmer the bot was driving.</param>
    /// <param name="restoreMovement">Whether to re-enable movement. Pass false when the game owns
    /// movement (events, menus) so the bot does not unfreeze the farmer mid-cutscene.</param>
    public static void ResetFarmerState(Farmer farmer, bool restoreMovement = true)
    {
        farmer.toolOverrideFunction = null;
        farmer.toolPower.Value = 0;
        farmer.stopJittering();
        if (!restoreMovement)
            return;

        farmer.UsingTool = false;
        farmer.CanMove = true;
        farmer.FarmerSprite.PauseForSingleAnimation = false;
        farmer.forceCanMove();
    }

    /// <summary>
    /// Shorten every frame of the animation just started, the same way the game lengthens them
    /// for an exhausted farmer, so the watering speed setting speeds up the use but not walking.
    /// </summary>
    private static void ScaleAnimation(FarmerSprite sprite, float scale)
    {
        if (Math.Abs(scale - 1f) < 0.001f || sprite.CurrentAnimation == null)
            return;

        var frames = sprite.CurrentAnimation;
        for (int i = 0; i < frames.Count; i++)
        {
            var frame = frames[i];
            int milliseconds = Math.Max(1, (int)Math.Round(frame.milliseconds * scale));
            frames[i] = new FarmerSprite.AnimationFrame(frame.frame, milliseconds, frame.positionOffset, frame.armOffset, frame.flip, frame.frameStartBehavior, frame.frameEndBehavior, frame.xOffset);
        }

        sprite.interval = frames[0].milliseconds;
    }
}
