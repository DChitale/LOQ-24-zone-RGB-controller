// src-tauri/src/settings.rs
use serde::{Deserialize, Serialize};
use std::fs;
use std::path::PathBuf;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AppSettings {
    #[serde(default)]
    pub custom_zones: Vec<crate::custom::ZoneGroup>,

    #[serde(default)]
    pub custom_effects: Vec<crate::custom::SavedEffect>,

    /// Enable automatic fix on system startup
    pub auto_fix_on_startup: bool,
    
    /// Delay in seconds before running the fix after login
    pub startup_delay_seconds: u32,
    
    /// Fix lighting priority when app launches
    pub fix_on_app_launch: bool,

    #[serde(default = "default_brightness_level")]
    pub brightness_level: f32,

    #[serde(default = "default_ambient_sample_left")]
    pub ambient_sample_left_fraction: f32,

    #[serde(default = "default_ambient_sample_width")]
    pub ambient_sample_width_fraction: f32,

    #[serde(default = "default_preset_cycle_shortcut")]
    pub preset_cycle_shortcut: Option<String>,

    #[serde(default = "default_preset_cycle_effects")]
    pub preset_cycle_effects: Vec<String>,

    #[serde(default = "default_preset_tweaks")]
    pub preset_tweaks: std::collections::HashMap<String, std::collections::HashMap<String, crate::presets::ParameterValue>>,
}

impl Default for AppSettings {
    fn default() -> Self {
        Self {
            custom_zones: vec![],
            custom_effects: vec![],
            auto_fix_on_startup: false,  // Disabled by default - user must opt-in
            startup_delay_seconds: 60,
            fix_on_app_launch: true,
            brightness_level: 1.0,
            ambient_sample_left_fraction: 0.0,
            ambient_sample_width_fraction: 1.0,
            preset_cycle_shortcut: None,
            preset_cycle_effects: Vec::new(),
            preset_tweaks: std::collections::HashMap::new(),
        }
    }
}

impl AppSettings {
    pub fn remove_custom_effect(&mut self, id: &str) -> Result<(), String> {
        if id == "custom" && !self.custom_zones.is_empty() {
            self.custom_zones.clear();
        } else if id.starts_with(crate::custom::SAVED_PREFIX) {
            let index = self.custom_effects.iter().position(|effect| effect.id == id)
                .ok_or("Custom effect was not found")?;
            self.custom_effects.remove(index);
        } else {
            return Err("Custom effect was not found".into());
        }

        self.preset_cycle_effects.retain(|preset| !preset.eq_ignore_ascii_case(id));
        self.preset_tweaks.remove(id);
        Ok(())
    }
}

/// Default value for `brightness_level` used by serde's `default` attribute
fn default_brightness_level() -> f32 { 1.0 }

fn default_ambient_sample_left() -> f32 { 0.0 }
fn default_ambient_sample_width() -> f32 { 1.0 }

fn default_preset_cycle_shortcut() -> Option<String> { None }
fn default_preset_cycle_effects() -> Vec<String> { Vec::new() }

fn default_preset_tweaks() -> std::collections::HashMap<String, std::collections::HashMap<String, crate::presets::ParameterValue>> {
    std::collections::HashMap::new()
}

/// Get the path to the settings file
fn get_settings_path() -> Result<PathBuf, Box<dyn std::error::Error>> {
    let appdata = std::env::var("APPDATA")?;
    let app_dir = PathBuf::from(appdata).join("LightingControl");
    
    // Create directory if it doesn't exist
    fs::create_dir_all(&app_dir)?;
    
    Ok(app_dir.join("settings.json"))
}

/// Load settings from file
pub fn load_settings() -> Result<AppSettings, Box<dyn std::error::Error>> {
    let settings_path = get_settings_path()?;
    
    if !settings_path.exists() {
        // Return default settings if file doesn't exist
        return Ok(AppSettings::default());
    }
    
    let contents = fs::read_to_string(settings_path)?;
    let mut settings: AppSettings = serde_json::from_str(&contents)?;
    settings.preset_cycle_effects.retain(|id| !crate::presets::is_retired_preset(id));
    
    Ok(settings)
}

/// Save settings to file
pub fn save_settings(settings: &AppSettings) -> Result<(), Box<dyn std::error::Error>> {
    let settings_path = get_settings_path()?;
    let json = serde_json::to_string_pretty(settings)?;
    
    let temporary = settings_path.with_extension("json.tmp");
    fs::write(&temporary, json)?;
    fs::rename(temporary, settings_path)?;
    
    Ok(())
}
