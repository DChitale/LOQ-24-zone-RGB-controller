use crate::led_driver::{LedController, Color, NUM_ZONES};
use crate::effects::Effect;
use rand::Rng;

pub(crate) const DEFAULT_COLOR: Color = Color { r: 255, g: 21, b: 0 };

pub struct FerrariRpmEffect {
    color: Color,
    pos: f32,
    speed: f32,
    direction: f32,

    rpm: f32,
    redline: f32,

    shift_flash: i32,
    backfire: i32,
}

impl FerrariRpmEffect {
    pub fn new(color: Color) -> Self {
        Self {
            color,
            pos: -6.0,
            speed: 0.0,
            direction: 1.0,

            rpm: 0.2,
            redline: 1.0,

            shift_flash: 0,
            backfire: 0,
        }
    }
}

impl Effect for FerrariRpmEffect {
    fn start(&mut self) {
        self.pos = -6.0;
        self.speed = 0.0;
        self.direction = 1.0;
        self.rpm = 0.2;
        self.shift_flash = 0;
        self.backfire = 0;
    }

    fn update(&mut self, controller: &mut LedController, time: f32, delta: f32) {
        let mut rng = rand::thread_rng();
        let default_color = self.color == DEFAULT_COLOR;

        // === Soft throttle rhythm ===
        let mut throttle = (time * 2.0).sin(); // slower oscillation
        throttle = (throttle + 1.0) * 0.5;
        throttle = throttle.powf(1.2); // softer curve

        // === RPM smoothing ===
        let target_rpm = 0.2 + throttle * 0.5;
        self.rpm += (target_rpm - self.rpm) * 0.05; // smoother interpolation
        self.rpm = self.rpm.clamp(0.2, self.redline + 0.1);

        // === Redline limiter, less harsh ===
        if self.rpm >= self.redline {
            self.rpm -= 0.1; // softer RPM drop
            self.shift_flash = 2; // shorter flash
            self.backfire = rng.gen_range(1..=3); // smaller backfire
        }

        // === Speed & position ===
        self.speed = self.rpm * 1.2; // slower motion
        self.pos += self.speed * self.direction * delta * 50.0;

        // === Edge bounce, softer ===
        if self.pos > NUM_ZONES as f32 + 6.0 {
            self.direction = -1.0;
            self.backfire = 2;
        } else if self.pos < -6.0 {
            self.direction = 1.0;
            self.backfire = 2;
        }

        // === Clear buffer ===
        controller.fill(Color::black());

        // === Heat trail ===
        for z in 0..NUM_ZONES {
            let dist = (z as f32 - self.pos).abs();
            if dist < 6.0 {
                let mut heat = 1.0 - dist / 6.0;
                heat = heat.max(0.0).powf(1.5); // softer falloff

                let val = (0.2 + heat * (0.7 + self.rpm * 0.4)).min(1.0);

                let color = if default_color {
                    Color::from_hsv(5.0 + heat * 35.0, 1.0, val)
                } else {
                    self.color.scale(val)
                };
                controller.set_zone(z, color);
            }
        }

        // === Gear shift flash, softer ===
        if self.shift_flash > 0 {
            let center = self.pos.round() as i32;
            for dz in -1..=1 {
                let zi = center + dz;
                if zi >= 0 && zi < NUM_ZONES as i32 {
                    controller.set_zone(zi as usize, Color::white());
                }
            }
            self.shift_flash -= 1;
        }

        // === Backfire pops, softer ===
        if self.backfire > 0 {
            let tail = (self.pos - 2.0 * self.direction).round() as i32;
            if tail >= 0 && tail < NUM_ZONES as i32 {
                let color = match rng.gen_range(0..3) {
                    0 if default_color => Color::new(255, 140, 50),
                    1 if default_color => Color::new(255, 180, 80),
                    0 => self.color.scale(0.75),
                    1 => self.color,
                    _ => Color::white(),
                };
                controller.set_zone(tail as usize, color);
            }
            self.backfire -= 1;
        }

        // === Send via 0x04 (buffered per-zone) ===
        let _ = controller.flush_buffered();
    }

    fn name(&self) -> &str {
        "FerrariRpmEffect"
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::presets::{ParameterValue, PresetConfig};

    #[test]
    fn renders_selected_color_and_defaults_to_the_original_trail() {
        let mut preset = PresetConfig { name: "rpm".into(), parameters: Default::default() };
        let mut controller = LedController::buffer_only();
        crate::create_effect(&preset).unwrap().update(&mut controller, 0.0, 0.5);
        let default = controller.get_zone(0);
        assert!(default.r > default.g && default.g > 0 && default.b == 0);

        preset.parameters.insert("color".into(), ParameterValue::Color { r: 0, g: 0, b: 200 });
        crate::create_effect(&preset).unwrap().update(&mut controller, 0.0, 0.5);
        let selected = controller.get_zone(0);
        assert!(selected.b > 0 && selected.b <= 200);
        assert_eq!((selected.r, selected.g), (0, 0));
    }
}
