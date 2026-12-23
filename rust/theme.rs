use egui::{Color32, FontData, FontDefinitions, FontFamily, Painter, Pos2, Rect, Stroke, Vec2};

#[derive(Clone, Copy, Debug)]
pub struct VisionPalette {
    pub bg_window: Color32,
    pub bg_bar: Color32,
    pub bg_card: Color32,
    pub bg_input: Color32,
    pub primary: Color32,
    pub accent_green: Color32,
    pub accent_warn: Color32,
    pub accent_coral: Color32,
    pub text_main: Color32,
    pub text_sub: Color32,
    pub border_glass: Color32,
}

impl VisionPalette {
    pub fn for_theme(name: &str) -> Self {
        match name {
            "emerald" => Self {
                bg_window: Color32::from_rgb(6, 25, 17),
                bg_bar: Color32::from_rgb(10, 36, 25),
                bg_card: Color32::from_rgba_unmultiplied(15, 45, 33, 215),
                bg_input: Color32::from_rgba_unmultiplied(19, 51, 38, 220),
                primary: Color32::from_rgb(100, 237, 171),
                accent_green: Color32::from_rgb(100, 237, 171),
                accent_warn: Color32::from_rgb(255, 205, 92),
                accent_coral: Color32::from_rgb(244, 102, 114),
                text_main: Color32::from_rgb(255, 247, 235),
                text_sub: Color32::from_rgb(164, 198, 182),
                border_glass: Color32::from_rgba_unmultiplied(180, 242, 212, 72),
            },
            "midnight" => Self {
                bg_window: Color32::from_rgb(10, 14, 28),
                bg_bar: Color32::from_rgb(16, 22, 42),
                bg_card: Color32::from_rgba_unmultiplied(22, 30, 56, 215),
                bg_input: Color32::from_rgba_unmultiplied(28, 38, 68, 220),
                primary: Color32::from_rgb(112, 178, 255),
                accent_green: Color32::from_rgb(100, 237, 171),
                accent_warn: Color32::from_rgb(255, 205, 92),
                accent_coral: Color32::from_rgb(244, 102, 114),
                text_main: Color32::from_rgb(245, 248, 255),
                text_sub: Color32::from_rgb(156, 174, 210),
                border_glass: Color32::from_rgba_unmultiplied(160, 200, 255, 72),
            },
            _ => Self {
                // Default VISION New Year theme (dark emerald + festive crimson accent)
                bg_window: Color32::from_rgb(6, 25, 17),
                bg_bar: Color32::from_rgb(11, 37, 27),
                bg_card: Color32::from_rgba_unmultiplied(15, 44, 33, 212),
                bg_input: Color32::from_rgba_unmultiplied(19, 51, 38, 218),
                primary: Color32::from_rgb(232, 69, 90),
                accent_green: Color32::from_rgb(100, 237, 171),
                accent_warn: Color32::from_rgb(255, 205, 92),
                accent_coral: Color32::from_rgb(244, 102, 114),
                text_main: Color32::from_rgb(255, 247, 235),
                text_sub: Color32::from_rgb(166, 202, 186),
                border_glass: Color32::from_rgba_unmultiplied(186, 236, 212, 74),
            },
        }
    }
}

pub fn install_vision_fonts(ctx: &egui::Context) {
    let mut fonts = FontDefinitions::default();
    fonts.font_data.insert(
        "flight_regular".to_owned(),
        FontData::from_static(include_bytes!("../assets/fonts/FlightRound-Regular.ttf")),
    );
    fonts.font_data.insert(
        "flight_bold".to_owned(),
        FontData::from_static(include_bytes!("../assets/fonts/FlightRound-Bold.ttf")),
    );
    fonts.font_data.insert(
        "gta_russian".to_owned(),
        FontData::from_static(include_bytes!("../assets/fonts/GTA-Russian.ttf")),
    );

    fonts
        .families
        .entry(FontFamily::Proportional)
        .or_default()
        .insert(0, "flight_regular".to_owned());
    fonts
        .families
        .entry(FontFamily::Name("bold".into()))
        .or_default()
        .push("flight_bold".to_owned());
    fonts
        .families
        .entry(FontFamily::Name("display".into()))
        .or_default()
        .push("gta_russian".to_owned());

    ctx.set_fonts(fonts);
}

struct Flake {
    x: f32,
    y: f32,
    r: f32,
    speed_y: f32,
    sway_amp: f32,
    sway_freq: f32,
    phase: f32,
    bright: bool,
}

/// 120 FPS native Rust New Year theme overlay (falling snow, accumulating snowdrift, garland + baubles).
pub struct NewYearOverlay {
    flakes: Vec<Flake>,
    bins: Vec<f32>,
    time_sec: f32,
    rng: u64,
    last_mode: String,
    last_w: f32,
}

impl NewYearOverlay {
    pub fn new() -> Self {
        let mut s = Self {
            flakes: Vec::new(),
            bins: vec![10.0; 64],
            time_sec: 0.0,
            rng: 0x517C_C1B7_2722_0A95,
            last_mode: String::new(),
            last_w: 0.0,
        };
        s.init_flakes(1280.0, 720.0, "normal");
        s
    }

    fn next_f32(&mut self) -> f32 {
        let mut x = self.rng;
        x ^= x >> 12;
        x ^= x << 25;
        x ^= x >> 27;
        self.rng = x;
        let v = x.wrapping_mul(0x2545_F491_4F6C_DD1D);
        ((v >> 40) as f32) / ((1u32 << 24) as f32)
    }

    fn init_flakes(&mut self, w: f32, h: f32, mode: &str) {
        self.last_mode = mode.to_string();
        self.last_w = w;
        let count = match mode {
            "blizzard" => 145,
            "snowy" => 105,
            _ => 58,
        };
        let speed_mult = match mode {
            "blizzard" => 2.4,
            "snowy" => 1.25,
            _ => 1.0,
        };
        self.flakes.clear();
        for _ in 0..count {
            let r = 1.4 + self.next_f32() * 2.2;
            let x = self.next_f32() * w;
            let y = self.next_f32() * h;
            let speed_y = (24.0 + r * 14.0 + self.next_f32() * 14.0) * speed_mult;
            let sway_amp = 12.0 + self.next_f32() * 18.0;
            let sway_freq = 0.8 + self.next_f32() * 1.1;
            let phase = self.next_f32() * std::f32::consts::TAU;
            self.flakes.push(Flake {
                x,
                y,
                r,
                speed_y,
                sway_amp,
                sway_freq,
                phase,
                bright: r > 2.4,
            });
        }
        for (i, b) in self.bins.iter_mut().enumerate() {
            let wave = (i as f32 * 0.25).sin() * 4.5 + (i as f32 * 0.6).cos() * 2.5;
            *b = (10.0 + wave).clamp(4.0, 22.0);
        }
    }

    pub fn update_and_paint(
        &mut self,
        painter: &Painter,
        rect: Rect,
        dt: f32,
        snow_on: bool,
        garland_on: bool,
        snow_mode: &str,
        paused: bool,
    ) {
        let w = rect.width().max(64.0);
        let h = rect.height().max(64.0);
        if self.last_mode != snow_mode || (self.last_w - w).abs() > 120.0 {
            self.init_flakes(w, h, snow_mode);
        }

        if !paused {
            let dt_c = dt.clamp(0.001, 0.05);
            self.time_sec += dt_c;

            if snow_on {
                let wind = if snow_mode == "blizzard" {
                    95.0 + (self.time_sec * 1.2).sin() * 35.0
                } else {
                    0.0
                };
                let max_drift = if snow_mode == "snowy" { 34.0 } else { 26.0 };
                let b_len = self.bins.len();
                let mut respawn: Vec<usize> = Vec::new();
                for (idx, f) in self.flakes.iter_mut().enumerate() {
                    f.y += f.speed_y * dt_c;
                    f.x += ((self.time_sec * f.sway_freq + f.phase).sin() * f.sway_amp + wind) * dt_c;
                    if f.x < -8.0 {
                        f.x = w + 6.0;
                    } else if f.x > w + 8.0 {
                        f.x = -6.0;
                    }
                    if f.y > h - 36.0 {
                        let bi = (((f.x / w).clamp(0.0, 1.0)) * (b_len - 1) as f32) as usize;
                        self.bins[bi] = (self.bins[bi] + 0.35).min(max_drift);
                        if bi > 0 {
                            self.bins[bi - 1] = (self.bins[bi - 1] + 0.16).min(max_drift);
                        }
                        if bi + 1 < b_len {
                            self.bins[bi + 1] = (self.bins[bi + 1] + 0.16).min(max_drift);
                        }
                        respawn.push(idx);
                    }
                }
                for idx in respawn {
                    let nx = self.next_f32() * w;
                    let ny = -6.0 - self.next_f32() * 18.0;
                    self.flakes[idx].x = nx;
                    self.flakes[idx].y = ny;
                }
            }
        }

        if snow_on {
            for f in &self.flakes {
                let c = if f.bright {
                    Color32::from_rgba_unmultiplied(245, 251, 255, 225)
                } else {
                    Color32::from_rgba_unmultiplied(210, 236, 255, 155)
                };
                painter.circle_filled(rect.min + Vec2::new(f.x, f.y), f.r, c);
            }

            // Smooth snowdrift ridge above footer
            let base_y = rect.max.y - 44.0;
            let n = self.bins.len();
            let mut pts = Vec::with_capacity(n + 2);
            for (i, &bh) in self.bins.iter().enumerate() {
                let px = rect.min.x + (i as f32 / (n - 1) as f32) * w;
                pts.push(Pos2::new(px, base_y - bh));
            }
            pts.push(Pos2::new(rect.max.x, base_y + 4.0));
            pts.push(Pos2::new(rect.min.x, base_y + 4.0));
            painter.add(egui::Shape::convex_polygon(
                pts.clone(),
                Color32::from_rgba_unmultiplied(232, 245, 252, 220),
                Stroke::NONE,
            ));
            painter.add(egui::Shape::line(
                pts[..n].to_vec(),
                Stroke::new(1.5, Color32::from_rgba_unmultiplied(255, 255, 255, 240)),
            ));
        }

        if garland_on {
            let start_x = rect.min.x + w * 0.24;
            let end_x = rect.min.x + w * 0.72;
            let span = (end_x - start_x).max(120.0);
            let top_y = rect.min.y + 4.0;
            let steps = 28;
            let mut wire = Vec::with_capacity(steps + 1);
            for i in 0..=steps {
                let t = i as f32 / steps as f32;
                let sag = (t * std::f32::consts::PI).sin() * 14.0;
                wire.push(Pos2::new(start_x + t * span, top_y + sag));
            }
            painter.add(egui::Shape::line(
                wire,
                Stroke::new(1.8, Color32::from_rgba_unmultiplied(24, 54, 42, 230)),
            ));

            let colors = [
                Color32::from_rgb(255, 76, 102),
                Color32::from_rgb(255, 206, 78),
                Color32::from_rgb(76, 198, 255),
                Color32::from_rgb(92, 242, 168),
                Color32::from_rgb(212, 128, 255),
            ];
            let bulbs = 11;
            for i in 0..bulbs {
                let t = (i as f32 + 0.5) / bulbs as f32;
                let bx = start_x + t * span;
                let wire_y = top_y + (t * std::f32::consts::PI).sin() * 14.0;
                let drop_len = if i % 2 == 0 { 22.0 } else { 12.0 };
                let by = wire_y + drop_len;
                let col = colors[i % colors.len()];
                let twinkle = 0.65 + 0.35 * (self.time_sec * 3.0 + i as f32 * 1.1).sin();
                painter.line_segment(
                    [Pos2::new(bx, wire_y), Pos2::new(bx, by - 5.0)],
                    Stroke::new(1.0, Color32::from_rgba_unmultiplied(200, 225, 215, 140)),
                );
                let glow_a = (65.0 * twinkle) as u8;
                painter.circle_filled(
                    Pos2::new(bx, by),
                    9.5,
                    Color32::from_rgba_unmultiplied(col.r(), col.g(), col.b(), glow_a),
                );
                painter.circle_filled(Pos2::new(bx, by), 5.2, col);
                painter.circle_filled(
                    Pos2::new(bx - 1.6, by - 1.6),
                    1.6,
                    Color32::from_rgba_unmultiplied(255, 255, 255, 210),
                );
            }
        }
    }
}
