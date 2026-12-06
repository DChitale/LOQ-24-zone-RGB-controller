use crate::effects::Effect;
use crate::led_driver::{Color, LedController, NUM_ZONES};
use crate::presets::PresetConfig;
use serde::{Deserialize, Serialize};

#[derive(Clone, Debug, Deserialize, Serialize)]
pub struct ZoneGroup {
    pub zones: Vec<usize>,
    #[serde(flatten)]
    pub preset: PresetConfig,
}

pub const SAVED_PREFIX: &str = "custom:";

#[derive(Clone, Debug, Deserialize, Serialize)]
pub struct SavedEffect {
    pub id: String,
    pub name: String,
    pub groups: Vec<ZoneGroup>,
}

impl SavedEffect {
    pub fn store(mut self, effects: &mut Vec<Self>) -> Result<(), String> {
        let suffix = self.id.strip_prefix(SAVED_PREFIX).ok_or("Invalid custom effect ID")?;
        if suffix.len() != 32 || !suffix.bytes().all(|c| c.is_ascii_hexdigit()) {
            return Err("Invalid custom effect ID".into());
        }
        self.name = self.name.trim().to_owned();
        if self.name.is_empty() || self.name.chars().count() > 64 || self.name.chars().any(char::is_control) {
            return Err("Enter an effect name between 1 and 64 characters".into());
        }
        if self.groups.is_empty() {
            return Err("Assign an effect to at least one zone before saving".into());
        }
        let title = self.name.to_lowercase();
        if effects.iter().any(|effect| effect.id != self.id && effect.name.to_lowercase() == title) {
            return Err("A custom effect already uses this name".into());
        }
        if let Some(existing) = effects.iter_mut().find(|effect| effect.id == self.id) {
            *existing = self;
        } else {
            effects.push(self);
        }
        Ok(())
    }
}

struct Layer {
    zones: Vec<usize>,
    effect: Box<dyn Effect>,
    buffer: LedController,
}

pub struct CustomEffect {
    layers: Vec<Layer>,
}

impl CustomEffect {
    pub fn new(groups: &[ZoneGroup]) -> Result<Self, String> {
        let mut layers = Vec::new();
        let mut occupied = [false; NUM_ZONES];
        for group in groups {
            if group.zones.is_empty() { return Err("Select at least one zone".into()); }
            for &zone in &group.zones {
                if zone >= NUM_ZONES || occupied[zone] {
                    return Err("Each zone must be in range and assigned once".into());
                }
                occupied[zone] = true;
            }
            layers.push(Layer {
                zones: group.zones.clone(),
                effect: crate::create_effect(&group.preset)?,
                buffer: LedController::buffer_only(),
            });
        }
        Ok(Self { layers })
    }
}

impl Effect for CustomEffect {
    fn start(&mut self) {
        for layer in &mut self.layers { layer.effect.start(); }
    }

    fn key_events(&mut self, zones: &[u32], time: f32) {
        for layer in &mut self.layers { layer.effect.key_events(zones, time); }
    }

    fn update(&mut self, controller: &mut LedController, time: f32, delta: f32) {
        let mut frame = [Color::black(); NUM_ZONES];
        for layer in &mut self.layers {
            layer.effect.update(&mut layer.buffer, time, delta);
            for &zone in &layer.zones { frame[zone] = layer.buffer.get_zone(zone); }
        }
        controller.set_buffer(frame);
        let _ = controller.flush_buffered();
    }

    fn stop(&mut self, controller: &mut LedController) {
        for layer in &mut self.layers { layer.effect.stop(&mut layer.buffer); }
        let _ = controller.clear();
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn stores_independent_named_effects_and_rejects_duplicate_names() {
        let mut settings: crate::settings::AppSettings = serde_json::from_str(
            r#"{"auto_fix_on_startup":false,"startup_delay_seconds":60,"fix_on_app_launch":true}"#,
        ).unwrap();
        assert!(settings.custom_effects.is_empty());

        let first_id = "custom:00000000000000000000000000000001";
        let second_id = "custom:00000000000000000000000000000002";
        let profile = |id: &str, name: &str, zone| SavedEffect {
            id: id.into(),
            name: name.into(),
            groups: vec![ZoneGroup {
                zones: vec![zone],
                preset: PresetConfig { name: "staticColor".into(), parameters: Default::default() },
            }],
        };

        profile(first_id, " Desk ", 1).store(&mut settings.custom_effects).unwrap();
        assert!(profile(second_id, "desk", 23).store(&mut settings.custom_effects).is_err());
        profile(second_id, "Night", 23).store(&mut settings.custom_effects).unwrap();
        profile(first_id, "Office", 2).store(&mut settings.custom_effects).unwrap();

        let json = serde_json::to_string(&settings).unwrap();
        let restored: crate::settings::AppSettings = serde_json::from_str(&json).unwrap();
        assert_eq!(restored.custom_effects.len(), 2);
        assert_eq!(restored.custom_effects[0].name, "Office");
        assert_eq!(restored.custom_effects[0].groups[0].zones, [2]);
        assert_eq!(restored.custom_effects[1].name, "Night");
        assert_eq!(restored.custom_effects[1].groups[0].zones, [23]);
    }

    #[test]
    fn removing_custom_effects_preserves_other_assignments_and_cleans_up_the_cycle() {
        let mut settings = crate::settings::AppSettings::default();
        let removed = "custom:00000000000000000000000000000001";
        let kept = "custom:00000000000000000000000000000002";
        let group = ZoneGroup {
            zones: vec![23],
            preset: PresetConfig { name: "staticColor".into(), parameters: Default::default() },
        };
        settings.custom_zones.push(group.clone());
        for (id, name) in [(removed, "Desk"), (kept, "Night")] {
            SavedEffect { id: id.into(), name: name.into(), groups: vec![group.clone()] }
                .store(&mut settings.custom_effects).unwrap();
        }
        settings.preset_cycle_effects = [removed, "staticColor", kept].map(str::to_owned).to_vec();
        settings.preset_tweaks.insert(removed.into(), Default::default());
        settings.preset_tweaks.insert("staticColor".into(), Default::default());

        settings.remove_custom_effect(removed).unwrap();
        assert!(settings.remove_custom_effect(removed).is_err());
        assert!(settings.remove_custom_effect("staticColor").is_err());
        assert_eq!(settings.preset_cycle_effects, ["staticColor", kept]);
        assert!(!settings.preset_tweaks.contains_key(removed));
        assert!(settings.preset_tweaks.contains_key("staticColor"));
        assert_eq!(settings.custom_zones[0].zones, [23]);

        settings.remove_custom_effect("custom").unwrap();
        assert!(settings.custom_zones.is_empty());
        assert_eq!(settings.custom_effects.len(), 1);
        assert_eq!(settings.custom_effects[0].id, kept);
        assert_eq!(settings.custom_effects[0].groups[0].zones, [23]);
    }

    #[test]
    fn composes_disjoint_groups_and_keeps_unassigned_zones_dark() {
        let groups = serde_json::from_str::<Vec<ZoneGroup>>(r#"[
            {"zones":[0,1,23],"name":"staticColor","parameters":{"color":{"type":"Color","value":{"r":24,"g":0,"b":8}}}},
            {"zones":[6],"name":"staticColor","parameters":{"color":{"type":"Color","value":{"r":0,"g":90,"b":0}}}}
        ]"#).unwrap();
        let mut settings = crate::settings::AppSettings::default();
        settings.custom_zones = groups.clone();
        let saved = serde_json::to_string(&settings).unwrap();
        let restored: crate::settings::AppSettings = serde_json::from_str(&saved).unwrap();
        let mut effect = CustomEffect::new(&restored.custom_zones).unwrap();
        let mut output = LedController::buffer_only();
        effect.update(&mut output, 0.5, 0.04);
        assert_eq!(output.get_zone(0).r, 24);
        assert_eq!(output.get_zone(23).b, 8);
        assert_eq!(output.get_zone(6).g, 90);
        assert_eq!(output.get_zone(2).r, 0);
        let mut overlap = groups.clone();
        overlap[1].zones.push(1);
        assert!(CustomEffect::new(&overlap).is_err());
    }
}
