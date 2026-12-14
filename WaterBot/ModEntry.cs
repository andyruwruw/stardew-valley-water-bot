using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Tools;
using WaterBot.Framework;

namespace WaterBot;

/// <summary>The mod entry point. Wires SMAPI events and config menu.</summary>
public class ModEntry : Mod
{
    private ModConfig _config = null!;

    /// <summary>
    /// One bot per split-screen player. SMAPI raises input and game loop events once per
    /// screen with <see cref="Game1.player"/> set to that screen's farmer, so each event is
    /// forwarded to the current screen's bot. Static so the Harmony prefix can reach it.
    /// </summary>
    private static PerScreen<WateringBot> _bots = null!;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        _config.Validate();
        Logger.SetLogAction((msg, level) => Monitor.Log(msg, (LogLevel)level));

        _bots = new PerScreen<WateringBot>(() => new WateringBot(helper, _config));

        // Patch FarmerSprite.StopAnimation to prevent the game's input-release
        // loop from resetting the walk animation every frame while the bot is active.
        var harmony = new Harmony(this.ModManifest.UniqueID);
        harmony.Patch(
            original: AccessTools.Method(typeof(FarmerSprite), nameof(FarmerSprite.StopAnimation)),
            prefix: new HarmonyMethod(typeof(ModEntry), nameof(StopAnimation_Prefix))
        );

        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.GameLoop.UpdateTicked += (_, _) => _bots.Value.Update();
        helper.Events.Player.Warped += OnWarped;
        helper.Events.Display.RenderedWorld += (_, e) => _bots.Value.DrawRoute(e.SpriteBatch);
        helper.Events.GameLoop.GameLaunched += (_, _) => new ConfigMenu(helper, ModManifest, _config).Register();
    }

    /// <summary>
    /// Harmony prefix: skip <see cref="FarmerSprite.StopAnimation"/> for a farmer whose bot
    /// is walking. The game calls this via <c>Farmer.Halt()</c> every frame because
    /// no physical keys are held, which resets <c>currentSingleAnimation</c> to -1
    /// and <c>currentAnimationIndex</c> to 0, causing the walk animation to restart
    /// from frame 0 every tick instead of progressing through all 4 frames.
    /// Other farmers (other screens, remote players) are left alone.
    /// </summary>
    private static bool StopAnimation_Prefix(FarmerSprite __instance)
    {
        foreach (var (_, bot) in _bots.GetActiveValues())
        {
            if (bot.IsWalking && ReferenceEquals(bot.Sprite, __instance))
                return false; // skip original method
        }

        return true;
    }

    private void OnWarped(object? sender, WarpedEventArgs e)
    {
        if (e.IsLocalPlayer)
            _bots.Value.HandleWarped();
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        var bot = _bots.Value;

        if (_config.PreviewKey.JustPressed() && (bot.IsActive || (Context.IsPlayerFree && Game1.player.CurrentTool is WateringCan)))
        {
            Helper.Input.SuppressActiveKeybinds(_config.PreviewKey);
            bot.ToggleRoute(Game1.player);
            return;
        }

        if (bot.IsActive)
        {
            Helper.Input.Suppress(e.Button);
            if (bot.InGracePeriod)
                return;
            bot.Stop();
            return;
        }

        if (e.Button.IsActionButton() && IsPlayerWateringCrop())
        {
            Helper.Input.Suppress(e.Button);
            Logger.Debug("Trigger: player right-clicked crop with watering can.");
            bot.Start(Game1.player);
        }
        else if (_config.StartKey.JustPressed() && Context.IsPlayerFree && Game1.player.CurrentTool is WateringCan)
        {
            Helper.Input.SuppressActiveKeybinds(_config.StartKey);
            Logger.Debug("Trigger: start key pressed with watering can.");
            bot.Start(Game1.player);
        }
    }

    /// <summary>
    /// Check whether the player is holding a watering can and the cursor is over
    /// a tile (ground or garden pot) with a dry, living crop that needs watering.
    /// </summary>
    private static bool IsPlayerWateringCrop()
    {
        var player = Game1.player;
        if (player?.CurrentTool is not WateringCan || Game1.currentLocation is not GameLocation location)
            return false;

        // Get the tile the player is targeting
        var mousePos = Utility.PointToVector2(Game1.getMousePosition())
            + new Vector2(Game1.viewport.X, Game1.viewport.Y);
        var toolLocation = player.GetToolLocation(mousePos);
        var tile = new Point((int)(toolLocation.X / 64), (int)(toolLocation.Y / 64));

        return HoeDirtLookup.NeedsWatering(location, tile);
    }
}
