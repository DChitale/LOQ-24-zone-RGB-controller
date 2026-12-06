using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace RGBController.Models
{
    public class AppSettings
    {
        [JsonPropertyName("custom_zones")]
        public List<ZoneAssignment> CustomZones { get; set; } = new();

        [JsonPropertyName("custom_effects")]
        public List<SavedCustomEffect> CustomEffects { get; set; } = new();

        [JsonPropertyName("auto_fix_on_startup")]
        public bool AutoFixOnStartup { get; set; }

        [JsonPropertyName("startup_delay_seconds")]
        public uint StartupDelaySeconds { get; set; }

        [JsonPropertyName("fix_on_app_launch")]
        public bool FixOnAppLaunch { get; set; }

        [JsonPropertyName("brightness_level")]
        public float BrightnessLevel { get; set; }

        [JsonPropertyName("ambient_sample_left_fraction")]
        public float AmbientSampleLeftFraction { get; set; }

        [JsonPropertyName("ambient_sample_width_fraction")]
        public float AmbientSampleWidthFraction { get; set; }

        [JsonPropertyName("preset_cycle_shortcut")]
        public string? PresetCycleShortcut { get; set; }

        [JsonPropertyName("preset_cycle_effects")]
        public List<string> PresetCycleEffects { get; set; } = new();

        [JsonPropertyName("preset_tweaks")]
        public Dictionary<string, Dictionary<string, ParameterValue>> PresetTweaks { get; set; } = new();
    }

    public sealed class SavedCustomEffect
    {
        internal const string DraftId = "custom";
        internal const string SavedPrefix = "custom:";

        internal static bool IsCustom(string id) => id == DraftId || id.StartsWith(SavedPrefix, StringComparison.Ordinal);

        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("groups")]
        public List<ZoneAssignment> Groups { get; set; } = new();
    }

    public sealed class ZoneAssignment
    {
        [JsonPropertyName("zones")]
        public List<int> Zones { get; set; } = new();

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("parameters")]
        public Dictionary<string, ParameterValue> Parameters { get; set; } = new();
    }
}
