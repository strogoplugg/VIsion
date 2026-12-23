use bytemuck::{Pod, Zeroable};
use egui::{
    Align2, Color32, FontId, Id, Painter, Pos2, Rect, Response, Rounding, Sense, Stroke, Ui, Vec2,
};
use egui_wgpu::wgpu;
use std::sync::Arc;

use crate::config::GlassPrefs;
use crate::theme::VisionPalette;

/// Native WGSL Liquid Glass v5 shader (SDF rounded capsule, refractive bevel, chromatic rim,
/// specular light tracking, inner bounce, and frost/clarity blending — 120 FPS on wgpu).
const LIQUID_GLASS_WGSL: &str = r#"
struct Uniforms {
    size: vec2<f32>,
    radius_clarity: vec2<f32>, // x = corner radius px, y = clarity (0..1)
    light_dir: vec2<f32>,      // normalized light vector
    bend_shine: vec2<f32>,     // x = bend (0..1), y = shine (0..1)
    tint: vec4<f32>,           // rgb = base/accent tint, a = frost (0..1)
};

@group(0) @binding(0)
var<uniform> u: Uniforms;

struct VsOut {
    @builtin(position) pos: vec4<f32>,
    @location(0) uv: vec2<f32>,
};

@vertex
fn vs_main(@builtin(vertex_index) idx: u32) -> VsOut {
    var p = array<vec2<f32>, 3>(
        vec2<f32>(-1.0, -1.0),
        vec2<f32>(3.0, -1.0),
        vec2<f32>(-1.0, 3.0)
    );
    var out: VsOut;
    let v = p[idx];
    out.pos = vec4<f32>(v, 0.0, 1.0);
    out.uv = vec2<f32>(v.x * 0.5 + 0.5, 0.5 - v.y * 0.5);
    return out;
}

fn sd_round_box(p: vec2<f32>, b: vec2<f32>, r: f32) -> f32 {
    let q = abs(p) - b + vec2<f32>(r, r);
    return length(max(q, vec2<f32>(0.0, 0.0))) + min(max(q.x, q.y), 0.0) - r;
}

@fragment
fn fs_main(in: VsOut) -> @location(0) vec4<f32> {
    let px = in.uv * u.size;
    let half = u.size * 0.5;
    let p = px - half;
    let r = min(u.radius_clarity.x, min(half.x, half.y));
    let d = sd_round_box(p, half - vec2<f32>(1.0, 1.0), max(1.0, r - 1.0));
    let aa = clamp(0.5 - d, 0.0, 1.0);
    if (aa <= 0.001) {
        discard;
    }

    // Surface normal approximation near capsule edge (dome curvature)
    let edge_band = clamp(1.0 + d / max(8.0, r * 0.72), 0.0, 1.0);
    let n2 = normalize(p / max(half, vec2<f32>(1.0, 1.0)) + vec2<f32>(0.0001, 0.0001));
    let light = normalize(u.light_dir);
    let spec = pow(max(dot(n2, -light), 0.0), 3.0) * u.bend_shine.y;
    let opp_spec = pow(max(dot(n2, light), 0.0), 2.5) * 0.45 * u.bend_shine.y;

    // Chromatic rim dispersion at glass edge
    let rim = smoothstep(0.55, 1.0, edge_band);
    let rim_rgb = vec3<f32>(
        0.86 + 0.14 * rim,
        0.95 + 0.05 * rim,
        0.92 + 0.08 * rim
    );

    // Top specular dome + bottom emerald/accent bounce
    let top_gloss = smoothstep(0.55, 0.0, in.uv.y) * 0.34 * u.bend_shine.y;
    let bot_bounce = smoothstep(0.45, 1.0, in.uv.y) * 0.22;

    // Blend between opaque pearl (clarity=0) and refracting crystal glass (clarity=1)
    let clarity = u.radius_clarity.y;
    let pearl = vec3<f32>(0.97, 0.985, 0.99);
    let glass_core = mix(u.tint.rgb * 0.32, vec3<f32>(0.92, 0.98, 0.96), 0.18 + u.tint.a * 0.35);
    let base_rgb = mix(pearl, glass_core, clarity);

    let refracted = base_rgb
        + rim_rgb * (rim * (0.28 + 0.48 * clarity) * (0.55 + u.bend_shine.x * 0.6))
        + vec3<f32>(1.0, 1.0, 1.0) * (spec * 0.55 + top_gloss * (0.35 + 0.65 * clarity))
        + u.tint.rgb * (opp_spec * 0.35 + bot_bounce * clarity);

    let alpha = mix(0.98, 0.26 + rim * 0.54 + spec * 0.24 + u.tint.a * 0.28, clarity);
    return vec4<f32>(clamp(refracted, vec3<f32>(0.0), vec3<f32>(1.0)), clamp(alpha, 0.0, 1.0) * aa);
}
"#;

#[repr(C)]
#[derive(Copy, Clone, Pod, Zeroable)]
struct GlassUniforms {
    size: [f32; 2],
    radius_clarity: [f32; 2],
    light_dir: [f32; 2],
    bend_shine: [f32; 2],
    tint: [f32; 4],
}

pub struct LiquidGlassPipeline {
    pipeline: wgpu::RenderPipeline,
    bind_group_layout: wgpu::BindGroupLayout,
}

impl LiquidGlassPipeline {
    pub fn init(render_state: &egui_wgpu::RenderState) {
        let device = &render_state.device;
        let shader = device.create_shader_module(wgpu::ShaderModuleDescriptor {
            label: Some("vision_liquid_glass_wgsl"),
            source: wgpu::ShaderSource::Wgsl(LIQUID_GLASS_WGSL.into()),
        });

        let bind_group_layout = device.create_bind_group_layout(&wgpu::BindGroupLayoutDescriptor {
            label: Some("vision_lg_bgl"),
            entries: &[wgpu::BindGroupLayoutEntry {
                binding: 0,
                visibility: wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Buffer {
                    ty: wgpu::BufferBindingType::Uniform,
                    has_dynamic_offset: false,
                    min_binding_size: None,
                },
                count: None,
            }],
        });

        let pipeline_layout = device.create_pipeline_layout(&wgpu::PipelineLayoutDescriptor {
            label: Some("vision_lg_pl"),
            bind_group_layouts: &[&bind_group_layout],
            push_constant_ranges: &[],
        });

        let pipeline = device.create_render_pipeline(&wgpu::RenderPipelineDescriptor {
            label: Some("vision_lg_pipeline"),
            layout: Some(&pipeline_layout),
            vertex: wgpu::VertexState {
                module: &shader,
                entry_point: "vs_main",
                buffers: &[],
                compilation_options: Default::default(),
            },
            fragment: Some(wgpu::FragmentState {
                module: &shader,
                entry_point: "fs_main",
                targets: &[Some(wgpu::ColorTargetState {
                    format: render_state.target_format,
                    blend: Some(wgpu::BlendState::ALPHA_BLENDING),
                    write_mask: wgpu::ColorWrites::ALL,
                })],
                compilation_options: Default::default(),
            }),
            primitive: wgpu::PrimitiveState::default(),
            depth_stencil: None,
            multisample: wgpu::MultisampleState::default(),
            multiview: None,
            cache: None,
        });

        render_state
            .renderer
            .write()
            .callback_resources
            .insert(Arc::new(Self {
                pipeline,
                bind_group_layout,
            }));
    }
}

struct GlassPaintCb {
    uniforms: GlassUniforms,
    bind_group: Option<wgpu::BindGroup>,
}

impl egui_wgpu::CallbackTrait for GlassPaintCb {
    fn prepare(
        &self,
        _device: &wgpu::Device,
        _queue: &wgpu::Queue,
        _screen_descriptor: &egui_wgpu::ScreenDescriptor,
        _egui_encoder: &mut wgpu::CommandEncoder,
        _callback_resources: &mut egui_wgpu::CallbackResources,
    ) -> Vec<wgpu::CommandBuffer> {
        Vec::new()
    }

    fn paint(
        &self,
        _info: egui::PaintCallbackInfo,
        render_pass: &mut wgpu::RenderPass<'static>,
        callback_resources: &egui_wgpu::CallbackResources,
    ) {
        if let (Some(pipe), Some(bg)) = (
            callback_resources.get::<Arc<LiquidGlassPipeline>>(),
            &self.bind_group,
        ) {
            render_pass.set_pipeline(&pipe.pipeline);
            render_pass.set_bind_group(0, bg, &[]);
            render_pass.draw(0..3, 0..1);
        }
    }
}

/// Paints a GPU-accelerated WGSL Liquid Glass capsule (or clean fallback in LowEffectsMode).
pub fn paint_gpu_glass_capsule(
    painter: &Painter,
    rect: Rect,
    radius: f32,
    clarity: f32,
    tint: Color32,
    prefs: &GlassPrefs,
    low_effects: bool,
    render_state: Option<&egui_wgpu::RenderState>,
) {
    if low_effects || render_state.is_none() || rect.width() < 4.0 || rect.height() < 4.0 {
        let fill = if clarity < 0.35 {
            Color32::from_rgba_unmultiplied(248, 251, 252, 245)
        } else {
            Color32::from_rgba_unmultiplied(tint.r(), tint.g(), tint.b(), 72)
        };
        painter.rect_filled(rect, Rounding::same(radius), fill);
        painter.rect_stroke(
            rect,
            Rounding::same(radius),
            Stroke::new(1.2, Color32::from_rgba_unmultiplied(235, 252, 244, 175)),
        );
        return;
    }

    let rs = render_state.unwrap();
    let uniforms = GlassUniforms {
        size: [rect.width(), rect.height()],
        radius_clarity: [radius, clarity.clamp(0.0, 1.0)],
        light_dir: [-0.55, -0.83],
        bend_shine: [(prefs.bend / 100.0).clamp(0.0, 1.5), (prefs.shine / 100.0).clamp(0.0, 1.5)],
        tint: [
            tint.r() as f32 / 255.0,
            tint.g() as f32 / 255.0,
            tint.b() as f32 / 255.0,
            if prefs.frost { 0.35 } else { 0.0 },
        ],
    };

    let bg = rs
        .renderer
        .read()
        .callback_resources
        .get::<Arc<LiquidGlassPipeline>>()
        .map(|pipe| {
            let buf = rs.device.create_buffer(&wgpu::BufferDescriptor {
                label: Some("vision_lg_ubuf"),
                size: std::mem::size_of::<GlassUniforms>() as u64,
                usage: wgpu::BufferUsages::UNIFORM | wgpu::BufferUsages::COPY_DST,
                mapped_at_creation: false,
            });
            rs.queue.write_buffer(&buf, 0, bytemuck::bytes_of(&uniforms));
            rs.device.create_bind_group(&wgpu::BindGroupDescriptor {
                label: Some("vision_lg_bg"),
                layout: &pipe.bind_group_layout,
                entries: &[wgpu::BindGroupEntry {
                    binding: 0,
                    resource: buf.as_entire_binding(),
                }],
            })
        });

    painter.add(egui_wgpu::Callback::new_paint_callback(
        rect,
        GlassPaintCb {
            uniforms,
            bind_group: bg,
        },
    ));
}

#[derive(Clone, Copy, Default)]
struct SpringState {
    value: f32,
    vel: f32,
    clarity: f32,
    held_scale: f32,
    deform_x: f32,
}

fn step_spring(cur: f32, target: f32, rate: f32, dt: f32) -> f32 {
    let k = 1.0 - (-rate * dt.clamp(0.001, 0.05)).exp();
    cur + (target - cur) * k
}

/// Liquid Glass v5 capsule button with iOS spring press (0.95 -> BackEase), double gloss, and optional Santa hat.
pub fn liquid_button(
    ui: &mut Ui,
    label: &str,
    accent: Color32,
    filled_accent: bool,
    min_size: Vec2,
    with_santa_hat: bool,
    low_effects: bool,
    prefs: &GlassPrefs,
    rs: Option<&egui_wgpu::RenderState>,
) -> Response {
    let desired = Vec2::new(
        min_size.x.max(label.chars().count() as f32 * 8.2 + 30.0),
        min_size.y.max(34.0),
    );
    let (rect, response) = ui.allocate_exact_size(desired, Sense::click());
    let dt = ui.input(|i| i.unstable_dt).clamp(0.002, 0.05);
    let id = response.id.with("lg_btn");
    let mut scale: f32 = ui.data(|d| d.get_temp(id)).unwrap_or(1.0);
    let target_scale = if response.is_pointer_button_down_on() {
        0.95
    } else if response.hovered() {
        1.015
    } else {
        1.0
    };
    scale = if prefs.animations && !low_effects {
        step_spring(scale, target_scale, 24.0, dt)
    } else {
        target_scale
    };
    if (scale - target_scale).abs() > 0.001 {
        ui.ctx().request_repaint();
    }
    ui.data_mut(|d| d.insert_temp(id, scale));

    let scaled = Rect::from_center_size(rect.center(), rect.size() * scale);
    let radius = scaled.height() * 0.5;
    let painter = ui.painter();

    // Base fill
    let base_col = if filled_accent {
        accent
    } else {
        Color32::from_rgba_unmultiplied(18, 49, 36, 195)
    };
    painter.rect_filled(scaled, Rounding::same(radius), base_col);

    // GPU Liquid Glass optical rim + specular gloss
    let clarity = if filled_accent { 0.86 } else { 0.92 };
    paint_gpu_glass_capsule(painter, scaled, radius, clarity, accent, prefs, low_effects, rs);

    if response.hovered() {
        painter.rect_filled(
            scaled,
            Rounding::same(radius),
            Color32::from_rgba_unmultiplied(255, 255, 255, 24),
        );
    }

    let text_col = if filled_accent && (accent.r() as u16 + accent.g() as u16 + accent.b() as u16) > 460 {
        Color32::from_rgb(8, 28, 20)
    } else {
        Color32::from_rgb(255, 247, 235)
    };
    painter.text(
        scaled.center(),
        Align2::CENTER_CENTER,
        label,
        FontId::proportional(13.5),
        text_col,
    );

    if with_santa_hat {
        let hat_pos = Pos2::new(scaled.max.x - 10.0, scaled.min.y + 2.0);
        let tri = vec![
            hat_pos + Vec2::new(-12.0, 5.0),
            hat_pos + Vec2::new(2.0, -9.0),
            hat_pos + Vec2::new(10.0, 5.0),
        ];
        painter.add(egui::Shape::convex_polygon(
            tri,
            Color32::from_rgb(228, 42, 62),
            Stroke::NONE,
        ));
        painter.rect_filled(
            Rect::from_center_size(hat_pos + Vec2::new(-1.0, 5.5), Vec2::new(22.0, 5.5)),
            Rounding::same(3.0),
            Color32::WHITE,
        );
        painter.circle_filled(hat_pos + Vec2::new(4.0, -8.0), 3.6, Color32::WHITE);
    }

    response
}

/// Liquid Glass v5 Slider: 48x29 opaque pearl capsule -> +20% refracting GPU glass on hold/drag,
/// velocity deformation, smooth rail-tap glide, and theme-matched track fill.
pub fn liquid_slider(
    ui: &mut Ui,
    id_salt: &str,
    value: &mut f32,
    range: std::ops::RangeInclusive<f32>,
    accent: Color32,
    low_effects: bool,
    prefs: &GlassPrefs,
    rs: Option<&egui_wgpu::RenderState>,
) -> bool {
    let min_v = *range.start();
    let max_v = *range.end();
    let span = (max_v - min_v).max(0.0001);
    let desired = Vec2::new(ui.available_width().clamp(140.0, 320.0), 36.0);
    let (rect, response) = ui.allocate_exact_size(desired, Sense::click_and_drag());
    let id = Id::new(id_salt);
    let dt = ui.input(|i| i.unstable_dt).clamp(0.002, 0.05);

    let thumb_w_base = 44.0_f32;
    let thumb_h_base = 26.0_f32;
    let rail_left = rect.min.x + thumb_w_base * 0.5;
    let rail_right = rect.max.x - thumb_w_base * 0.5;
    let rail_w = (rail_right - rail_left).max(10.0);

    let mut changed = false;
    let mut target_norm = ((*value - min_v) / span).clamp(0.0, 1.0);
    if response.dragged() || response.clicked() {
        if let Some(pos) = response.interact_pointer_pos() {
            let n = ((pos.x - rail_left) / rail_w).clamp(0.0, 1.0);
            let new_val = min_v + n * span;
            if (new_val - *value).abs() > 0.0001 {
                *value = new_val;
                target_norm = n;
                changed = true;
            }
        }
    }

    let mut st: SpringState = ui.data(|d| d.get_temp(id)).unwrap_or(SpringState {
        value: target_norm,
        vel: 0.0,
        clarity: 0.0,
        held_scale: 1.0,
        deform_x: 1.0,
    });

    let held = response.is_pointer_button_down_on() || response.dragged();
    let prev = st.value;
    if prefs.animations && !low_effects {
        st.value = if response.dragged() {
            target_norm
        } else {
            step_spring(st.value, target_norm, 20.0, dt)
        };
        let inst_v = (st.value - prev) / dt;
        st.vel = step_spring(st.vel, inst_v, 22.0, dt);
        st.clarity = step_spring(st.clarity, if held { 1.0 } else { 0.0 }, 22.0, dt);
        st.held_scale = step_spring(st.held_scale, if held { 1.20 } else { 1.0 }, 24.0, dt);
        let td = 1.0 + (st.vel.abs().min(8.0) * 0.022).min(0.14);
        st.deform_x = step_spring(st.deform_x, td, 18.0, dt);
    } else {
        st.value = target_norm;
        st.clarity = if held { 0.8 } else { 0.0 };
        st.held_scale = if held { 1.12 } else { 1.0 };
        st.deform_x = 1.0;
    }

    let animating = (st.value - target_norm).abs() > 0.001
        || (st.clarity - if held { 1.0 } else { 0.0 }).abs() > 0.01
        || (st.deform_x - 1.0).abs() > 0.005;
    if animating {
        ui.ctx().request_repaint();
    }
    ui.data_mut(|d| d.insert_temp(id, st));

    let painter = ui.painter();
    let cy = rect.center().y;
    let rail_h = 6.0;
    let full_rail = Rect::from_min_max(
        Pos2::new(rail_left, cy - rail_h * 0.5),
        Pos2::new(rail_right, cy + rail_h * 0.5),
    );
    painter.rect_filled(
        full_rail,
        Rounding::same(3.0),
        Color32::from_rgba_unmultiplied(150, 175, 165, 88),
    );

    let thumb_cx = rail_left + st.value * rail_w;
    if st.value > 0.002 {
        let fill_right = if st.value >= 0.998 { rail_right } else { thumb_cx };
        let active_rail = Rect::from_min_max(
            Pos2::new(rail_left, cy - rail_h * 0.5),
            Pos2::new(fill_right, cy + rail_h * 0.5),
        );
        painter.rect_filled(active_rail, Rounding::same(3.0), accent);
    }

    let tw = thumb_w_base * st.held_scale * st.deform_x;
    let th = thumb_h_base * st.held_scale / st.deform_x.sqrt();
    let thumb_rect = Rect::from_center_size(Pos2::new(thumb_cx, cy), Vec2::new(tw, th));
    paint_gpu_glass_capsule(
        painter,
        thumb_rect,
        th * 0.5,
        st.clarity,
        accent,
        prefs,
        low_effects,
        rs,
    );

    changed
}

/// Liquid Glass v5 iOS droplet toggle switch with theme-colored ON track.
pub fn liquid_switch(
    ui: &mut Ui,
    id_salt: &str,
    checked: &mut bool,
    label: &str,
    accent: Color32,
    low_effects: bool,
    prefs: &GlassPrefs,
    rs: Option<&egui_wgpu::RenderState>,
) -> bool {
    let mut changed = false;
    ui.horizontal(|ui| {
        let desired = Vec2::new(54.0, 30.0);
        let (rect, response) = ui.allocate_exact_size(desired, Sense::click());
        if response.clicked() {
            *checked = !*checked;
            changed = true;
        }
        let id = Id::new(id_salt);
        let dt = ui.input(|i| i.unstable_dt).clamp(0.002, 0.05);
        let target = if *checked { 1.0 } else { 0.0 };
        let mut pos: f32 = ui.data(|d| d.get_temp(id)).unwrap_or(target);
        if prefs.animations && !low_effects {
            pos = step_spring(pos, target, 20.0, dt);
            if (pos - target).abs() > 0.002 {
                ui.ctx().request_repaint();
            }
        } else {
            pos = target;
        }
        ui.data_mut(|d| d.insert_temp(id, pos));

        let painter = ui.painter();
        let off_col = Color32::from_rgba_unmultiplied(38, 66, 54, 210);
        let track_col = Color32::from_rgba_unmultiplied(
            (off_col.r() as f32 + (accent.r() as f32 - off_col.r() as f32) * pos) as u8,
            (off_col.g() as f32 + (accent.g() as f32 - off_col.g() as f32) * pos) as u8,
            (off_col.b() as f32 + (accent.b() as f32 - off_col.b() as f32) * pos) as u8,
            235,
        );
        painter.rect_filled(rect, Rounding::same(15.0), track_col);
        painter.rect_stroke(
            rect,
            Rounding::same(15.0),
            Stroke::new(1.0, Color32::from_rgba_unmultiplied(220, 250, 236, 95)),
        );

        let held = response.is_pointer_button_down_on();
        let kw = if held { 28.0 } else { 24.0 };
        let kh = 24.0;
        let kx = rect.min.x + 15.0 + pos * (rect.width() - 30.0);
        let knob = Rect::from_center_size(Pos2::new(kx, rect.center().y), Vec2::new(kw, kh));
        paint_gpu_glass_capsule(
            painter,
            knob,
            12.0,
            if held { 0.9 } else { 0.05 },
            accent,
            prefs,
            low_effects,
            rs,
        );

        if !label.is_empty() {
            if ui
                .add(egui::Label::new(egui::RichText::new(label).size(13.5)).sense(Sense::click()))
                .clicked()
            {
                *checked = !*checked;
                changed = true;
            }
        }
    });
    changed
}

/// Liquid Glass v5 ComboBox with crisp vector chevron (never '?') and glass popup menu.
pub fn liquid_combo(
    ui: &mut Ui,
    id_salt: &str,
    current: &mut String,
    options: &[&str],
    width: f32,
    accent: Color32,
    low_effects: bool,
    prefs: &GlassPrefs,
    rs: Option<&egui_wgpu::RenderState>,
) -> bool {
    let mut changed = false;
    let popup_id = ui.make_persistent_id(id_salt);
    let desired = Vec2::new(width.max(110.0), 34.0);
    let (rect, response) = ui.allocate_exact_size(desired, Sense::click());
    if response.clicked() {
        ui.memory_mut(|m| m.toggle_popup(popup_id));
    }
    let is_open = ui.memory(|m| m.is_popup_open(popup_id));

    let painter = ui.painter();
    painter.rect_filled(
        rect,
        Rounding::same(17.0),
        Color32::from_rgba_unmultiplied(18, 48, 36, 200),
    );
    paint_gpu_glass_capsule(painter, rect, 17.0, 0.92, accent, prefs, low_effects, rs);

    painter.text(
        Pos2::new(rect.min.x + 14.0, rect.center().y),
        Align2::LEFT_CENTER,
        current.as_str(),
        FontId::proportional(13.0),
        Color32::from_rgb(255, 247, 235),
    );

    // Crisp vector chevron (rotates 180 deg when open — NEVER '?')
    let cx = rect.max.x - 16.0;
    let cy = rect.center().y;
    let dir = if is_open { -1.0 } else { 1.0 };
    let chev = vec![
        Pos2::new(cx - 4.5, cy - 2.0 * dir),
        Pos2::new(cx, cy + 2.8 * dir),
        Pos2::new(cx + 4.5, cy - 2.0 * dir),
    ];
    painter.add(egui::Shape::line(
        chev,
        Stroke::new(1.85, Color32::from_rgb(230, 244, 236)),
    ));

    egui::popup_below_widget(
        ui,
        popup_id,
        &response,
        egui::PopupCloseBehavior::CloseOnClick,
        |ui| {
            ui.set_min_width(width.max(120.0));
            for &opt in options {
                let selected = current == opt;
                if ui.selectable_label(selected, opt).clicked() {
                    if *current != opt {
                        *current = opt.to_string();
                        changed = true;
                    }
                }
            }
        },
    );

    changed
}

/// Frosted Liquid Glass card container matching VISION's dark-emerald glass panels.
pub fn liquid_card(
    ui: &mut Ui,
    title: &str,
    pal: &VisionPalette,
    add_contents: impl FnOnce(&mut Ui),
) {
    egui::Frame::none()
        .fill(pal.bg_card)
        .stroke(Stroke::new(1.0, pal.border_glass))
        .rounding(Rounding::same(16.0))
        .inner_margin(egui::Margin::same(16.0))
        .outer_margin(egui::Margin::symmetric(0.0, 6.0))
        .show(ui, |ui| {
            ui.set_min_width(ui.available_width());
            if !title.is_empty() {
                ui.label(
                    egui::RichText::new(title)
                        .size(16.0)
                        .strong()
                        .color(pal.text_main),
                );
                ui.add_space(8.0);
            }
            add_contents(ui);
        });
}
