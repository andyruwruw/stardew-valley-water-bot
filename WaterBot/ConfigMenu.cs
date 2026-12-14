using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using WaterBot.Framework;

namespace WaterBot;

/// <summary>
/// Registers the mod's options with Generic Mod Config Menu, if it is installed. Each option's
/// label and tooltip come from the <c>config.&lt;key&gt;.name</c> and <c>.desc</c> translations.
/// </summary>
internal sealed class ConfigMenu
{
    private readonly IModHelper _helper;
    private readonly IManifest _manifest;
    private readonly ModConfig _config;
    private IGenericModConfigMenuApi _api = null!;

    public ConfigMenu(IModHelper helper, IManifest manifest, ModConfig config)
    {
        _helper = helper;
        _manifest = manifest;
        _config = config;
    }

    /// <summary>Register every option. Does nothing if GMCM isn't installed.</summary>
    public void Register()
    {
        var api = _helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (api is null)
            return;

        _api = api;
        _api.Register(
            mod: _manifest,
            reset: _config.ResetToDefaults,
            save: () =>
            {
                _config.Validate();
                _helper.WriteConfig(_config);
            });

        AddKeybind("start_key", () => _config.StartKey, value => _config.StartKey = value);
        AddKeybind("preview_key", () => _config.PreviewKey, value => _config.PreviewKey = value);
        AddBool("use_small_grouping", () => _config.UseSmallGrouping, value => _config.UseSmallGrouping = value);
        AddBool("refill_on_finish", () => _config.RefillOnFinish, value => _config.RefillOnFinish = value);
        AddNumber("refill_if_lower", () => _config.RefillIfLower, value => _config.RefillIfLower = value, min: 0, max: 100);
        AddBool("redo_path_on_refill", () => _config.RedoPathOnRefill, value => _config.RedoPathOnRefill = value);
        AddBool("water_pet_bowl", () => _config.WaterPetBowl, value => _config.WaterPetBowl = value);
        AddBool("return_to_start", () => _config.ReturnToStart, value => _config.ReturnToStart = value);
        AddNumber("min_stamina_reserve", () => _config.MinStaminaReserve, value => _config.MinStaminaReserve = value, min: 0, max: 100);
        AddBool("use_charged_watering", () => _config.UseChargedWatering, value => _config.UseChargedWatering = value);
        AddNumber("max_charge_level", () => _config.MaxChargeLevel, value => _config.MaxChargeLevel = value, min: 0, max: ChargeShapes.MaxLevel);
        AddNumber("watering_speed", () => _config.WateringSpeed, value => _config.WateringSpeed = value, min: ModConfig.MinWateringSpeed, max: ModConfig.MaxWateringSpeed, interval: 25, format: value => $"{value}%");
        AddBool("run_while_watering", () => _config.RunWhileWatering, value => _config.RunWhileWatering = value);
    }

    private void AddBool(string key, Func<bool> getValue, Action<bool> setValue) =>
        _api.AddBoolOption(_manifest, getValue, setValue, Name(key), Tooltip(key));

    private void AddNumber(string key, Func<int> getValue, Action<int> setValue, int min, int max, int? interval = null, Func<int, string>? format = null) =>
        _api.AddNumberOption(_manifest, getValue, setValue, Name(key), Tooltip(key), min, max, interval, format);

    private void AddKeybind(string key, Func<KeybindList> getValue, Action<KeybindList> setValue) =>
        _api.AddKeybindList(_manifest, getValue, setValue, Name(key), Tooltip(key));

    private Func<string> Name(string key) => () => _helper.Translation.Get($"config.{key}.name");

    private Func<string> Tooltip(string key) => () => _helper.Translation.Get($"config.{key}.desc");
}
