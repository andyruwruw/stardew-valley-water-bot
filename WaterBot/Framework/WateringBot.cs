using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;

namespace WaterBot.Framework;

/// <summary>
/// One split-screen player's watering bot: the game side of <see cref="IBotEnvironment"/> for one
/// farmer, driving the game-free <see cref="BotController"/>. <see cref="ModEntry"/> owns the SMAPI
/// event subscriptions and forwards them to the current screen's bot.
/// </summary>
internal sealed class WateringBot : IBotEnvironment
{
    private readonly IModHelper _helper;
    private readonly FarmerMover _mover = new();
    private readonly TileGrid _grid = new();
    private readonly BotController _controller;
    private Farmer _farmer = null!;

    public WateringBot(IModHelper helper, ModConfig config)
    {
        _helper = helper;
        _controller = new BotController(this, config);
    }

    /// <summary>Whether the bot is running.</summary>
    public bool IsActive => _controller.IsActive;

    /// <summary>Whether the bot started recently enough that stop requests should be ignored.</summary>
    public bool InGracePeriod => _controller.InGracePeriod;

    /// <summary>
    /// Whether the bot is walking its farmer right now. The Harmony patch in <see cref="ModEntry"/>
    /// reads this to suppress <see cref="FarmerSprite.StopAnimation"/> for this farmer only.
    /// </summary>
    public bool IsWalking => _controller.IsWalking && _mover.IsMoving;

    /// <summary>The sprite of the farmer this bot is driving, or null before the first start.</summary>
    public FarmerSprite? Sprite => _farmer?.FarmerSprite;

    /// <summary>Start the bot for a farmer from their current tile.</summary>
    public void Start(Farmer farmer)
    {
        _farmer = farmer;
        _controller.Start();
    }

    /// <summary>Stop in response to a user interrupt.</summary>
    public void Stop() => _controller.Stop();

    /// <summary>Run one tick of the state machine.</summary>
    public void Update() => _controller.Update();

    /// <summary>Stop when the farmer changes location.</summary>
    public void HandleWarped() => _controller.HandleWarped();

    public bool IsWorldReady => Context.IsWorldReady;

    public bool IsHoldingWateringCan => _farmer.CurrentTool is WateringCan;

    public bool IsEventRunning => Game1.eventUp;

    public bool IsMenuOpen => Game1.activeClickableMenu != null;

    public int TimeOfDay => Game1.timeOfDay;

    public int Ticks => Game1.ticks;

    public Point PlayerTile => _farmer.TilePoint;

    public float Stamina => _farmer.Stamina;

    public int WaterLeft => (_farmer.CurrentTool as WateringCan)?.WaterLeft ?? 0;

    public int WaterCapacity => _farmer.CurrentTool switch
    {
        WateringCan { IsBottomless: true } => int.MaxValue,
        WateringCan can => can.waterCanMax,
        _ => 0
    };

    public WorldSnapshot Scan(bool includeBowls)
    {
        var location = _farmer.currentLocation;
        _grid.Load(location, _farmer);

        IReadOnlyList<IReadOnlyCollection<Point>> bowls = includeBowls
            ? PetBowlFinder.FindUnwateredBowls(location)
            : Array.Empty<IReadOnlyCollection<Point>>();

        return new WorldSnapshot(_grid, _grid.CropTiles, bowls);
    }

    public bool TargetNeedsWater(Point tile)
    {
        var location = _farmer.currentLocation;
        if (HoeDirtLookup.GetHoeDirtAt(location, tile) is HoeDirt hoeDirt)
            return HoeDirtLookup.NeedsWatering(hoeDirt);

        if (PetBowlFinder.GetBowlAt(location, tile) is PetBowl bowl)
            return !bowl.watered.Value;

        return false;
    }

    public MoveStatus StartPath(Point target)
    {
        WateringAnimator.ResetFarmerState(_farmer);
        return _mover.StartPath(_farmer, target, _farmer.currentLocation);
    }

    public MoveStatus UpdateMovement() => _mover.Update();

    public void Animate(Point target) => WateringAnimator.AnimateWatering(_farmer, target);

    public bool IsAnimationComplete => WateringAnimator.IsAnimationComplete(_farmer);

    public void Halt(bool restoreMovement)
    {
        _mover.Stop(halt: restoreMovement);
        WateringAnimator.ResetFarmerState(_farmer, restoreMovement);
    }

    public void ShowMessage(string key, MessageKind kind, object? tokens = null)
    {
        int type = kind switch
        {
            MessageKind.Info => HUDMessage.newQuest_type,
            MessageKind.Success => HUDMessage.achievement_type,
            _ => HUDMessage.error_type
        };

        Game1.addHUDMessage(new HUDMessage(_helper.Translation.Get(key, tokens), type));
    }
}
