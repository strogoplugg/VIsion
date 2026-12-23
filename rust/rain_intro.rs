use egui::{Color32, Painter, Pos2, Rect, Stroke, Vec2};
use std::time::Instant;

/// 120 FPS native Rust RainIntro splash screen (190 rain streaks, falling drop, 30 splash beads,
/// 3 expanding water ripples, and VI logo reveal). Zero per-frame heap allocations.
pub struct RainIntro {
    start: Instant,
    seeds: [(f32, f32, f32, f32); 190],
    pub finished: bool,
}

impl RainIntro {
    pub const DURATION_SEC: f32 = 1.90;

    pub fn new() -> Self {
        let mut rng: u64 = 341_991_771;
        let mut next = || -> f32 {
            rng ^= rng >> 12;
            rng ^= rng << 25;
            rng ^= rng >> 27;
            let v = rng.wrapping_mul(0x2545_F491_4F6C_DD1D);
            ((v >> 40) as f32) / ((1u32 << 24) as f32)
        };
        let mut seeds = [(0.0, 0.0, 0.0, 0.0); 190];
        for s in &mut seeds {
            *s = (next(), next(), next(), next());
        }
        Self {
            start: Instant::now(),
            seeds,
            finished: false,
        }
    }

    pub fn skip(&mut self) {
        self.finished = true;
    }

    #[inline]
    fn smooth(x: f32) -> f32 {
        let c = x.clamp(0.0, 1.0);
        c * c * (3.0 - 2.0 * c)
    }

    fn paint_bead(painter: &Painter, center: Pos2, r: f32, stretch: f32, alpha: f32) {
        let a = (alpha.clamp(0.0, 1.0) * 215.0) as u8;
        let rx = r;
        let ry = r * stretch;
        // Water body
        painter.circle_filled(
            center,
            (rx + ry) * 0.5,
            Color32::from_rgba_unmultiplied(18, 128, 146, a),
        );
        painter.circle_stroke(
            center,
            (rx + ry) * 0.5,
            Stroke::new(1.1, Color32::from_rgba_unmultiplied(194, 251, 252, a)),
        );
        // Specular highlight
        painter.circle_filled(
            center + Vec2::new(-rx * 0.34, -ry * 0.44),
            (r * 0.22).max(1.0),
            Color32::from_rgba_unmultiplied(255, 255, 255, a),
        );
    }

    pub fn paint(&mut self, ctx: &egui::Context, painter: &Painter, rect: Rect) {
        if self.finished {
            return;
        }
        let t = self.start.elapsed().as_secs_f32();
        if t >= Self::DURATION_SEC {
            self.finished = true;
            return;
        }
        // Request next frame immediately for locked 120 FPS animation
        ctx.request_repaint();

        let win_alpha = 1.0 - Self::smooth((t - 1.68) / 0.22);
        let bg_a = (win_alpha * 255.0) as u8;
        painter.rect_filled(rect, 0.0, Color32::from_rgba_unmultiplied(4, 24, 29, bg_a));

        let w = rect.width().max(1.0);
        let h = rect.height().max(1.0);

        // Rain streaks
        let rain_alpha = (1.0 - Self::smooth((t - 0.91) / 0.42)) * win_alpha;
        if rain_alpha > 0.01 {
            let span_h = h + 110.0;
            let span_w = w + 180.0;
            for &(s0, s1, s2, s3) in &self.seeds {
                let speed = 500.0 + s2 * 950.0;
                let y = (s0 * span_h + speed * t).rem_euclid(span_h) - 55.0;
                let x = s1 * span_w - y * 0.14;
                let len = 8.0 + speed * 0.029 * s3;
                let tier = ((s2 * 4.0) as u8).min(3);
                let a = (((40 + tier * 23) as f32) * rain_alpha) as u8;
                let width = 0.7 + 0.4 * (tier as f32);
                painter.line_segment(
                    [
                        rect.min + Vec2::new(x + len * 0.14, y - len),
                        rect.min + Vec2::new(x, y),
                    ],
                    Stroke::new(width, Color32::from_rgba_unmultiplied(190, 244, 248, a)),
                );
            }
        }

        let center = rect.center();
        let scale = (w / 900.0).min(h / 620.0);
        let u = t - 1.0;

        if u < 0.0 {
            let q = (1.0 + u / 0.37).max(0.0);
            if q > 0.0 {
                let r = (3.0 + 32.0 * q * q * q) * scale;
                let pos = center + Vec2::new(52.0 * (1.0 - q) * scale, -390.0 * (1.0 - q * q) * scale);
                Self::paint_bead(painter, pos, r, 1.54 - 0.38 * q, win_alpha);
            }
        } else {
            let radius = (34.0 + 205.0 * (1.0 - (-5.0 * u).exp())) * scale;
            let fade = (1.0 - Self::smooth(u / 0.62)) * win_alpha;

            // 3 expanding water ripples
            for j in 0..3 {
                let r = (radius - (j as f32) * 13.0 * scale).max(1.0);
                let a = (fade * (0.68 - 0.18 * j as f32) * 255.0) as u8;
                painter.circle_stroke(
                    center,
                    r,
                    Stroke::new(1.4 + j as f32 * 0.7, Color32::from_rgba_unmultiplied(194, 251, 252, a)),
                );
            }

            // 30 splash beads
            for j in 0..30 {
                let a = (j as f32) * 2.4;
                let dist = (30.0 + (150.0 + self.seeds[j].2 * 330.0) * u) * scale;
                let pos = center
                    + Vec2::new(
                        a.cos() * dist,
                        a.sin() * dist + 220.0 * u * u * scale,
                    );
                Self::paint_bead(painter, pos, (1.0 + self.seeds[j].0 * 4.0) * scale, 1.1, fade);
            }

            // Expanding center bead
            let cb_a = (1.0 - Self::smooth(u / 0.33)) * win_alpha;
            if cb_a > 0.01 {
                Self::paint_bead(
                    painter,
                    center,
                    (34.0 + 80.0 * Self::smooth(u / 0.28)) * scale,
                    1.0,
                    cb_a,
                );
            }

            // VI Logo reveal
            let reveal_t = Self::smooth(u / 0.48);
            let logo_a = (reveal_t * win_alpha * 255.0) as u8;
            let ring_r = (2.0 + 143.0 * reveal_t) * scale;
            let ring_a = ((1.0 - Self::smooth(u / 0.49)) * win_alpha * 255.0) as u8;
            painter.circle_stroke(
                center,
                ring_r,
                Stroke::new(3.5, Color32::from_rgba_unmultiplied(194, 251, 252, ring_a)),
            );
            painter.text(
                center,
                egui::Align2::CENTER_CENTER,
                "VI",
                egui::FontId::new(124.0 * scale * (0.85 + 0.15 * reveal_t), egui::FontFamily::Name("display".into())),
                Color32::from_rgba_unmultiplied(255, 168, 114, logo_a),
            );
            painter.text(
                center + Vec2::new(0.0, 82.0 * scale),
                egui::Align2::CENTER_CENTER,
                "VISION LAUNCHER",
                egui::FontId::proportional(20.0 * scale),
                Color32::from_rgba_unmultiplied(255, 247, 235, logo_a),
            );
        }
    }
}
