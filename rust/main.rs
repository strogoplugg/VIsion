#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod config;
mod i18n;
mod liquid_glass;
mod monitor;
mod rain_intro;
mod services;
mod social;
mod theme;
mod ui_tabs;

use eframe::egui;
use egui::{Color32, Pos2, Rect, RichText, Rounding, Stroke, Vec2};
use std::path::PathBuf;
use std::process::{Child, Command};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

use config::{AtomicConfigStore, LauncherConfig};
use i18n::{pick, tr, Lang};
use liquid_glass::{liquid_button, paint_gpu_glass_capsule, LiquidGlassPipeline};
use monitor::{run_3stage_diag_async, ConnectionDiag, MonitorController};
use rain_intro::RainIntro;
use services::{
    check_updates_async, download_and_stage_update_async, SafeSaveManager, SnapshotInfo,
    StreamerPrivacy, UpdateUiState, APP_VERSION,
};
use social::EmbeddedSocialHub;
use theme::{install_vision_fonts, NewYearOverlay, VisionPalette};
use ui_tabs::{draw_lens_editor_window, draw_tab, UiShared};

#[cfg(target_os = "windows")]
#[link(name = "winmm")]
extern "system" {
    fn timeBeginPeriod(u_period: u32) -> u32;
    fn timeEndPeriod(u_period: u32) -> u32;
}

struct TimerBoostGuard;
impl TimerBoostGuard {
    fn new() -> Self {
        #[cfg(target_os = "windows")]
        unsafe {
            timeBeginPeriod(1);
        }
        Self
    }
}
impl Drop for TimerBoostGuard {
    fn drop(&mut self) {
        #[cfg(target_os = "windows")]
        unsafe {
            timeEndPeriod(1);
        }
    }
}

struct VisionApp {
    cfg_store: AtomicConfigStore,
    cfg: LauncherConfig,
    corrupted_cfg_notice: Option<String>,
    active_tab: usize,
    tab_indicator_x: f32,
    tab_indicator_w: f32,

    intro: Option<RainIntro>,
    ny_overlay: NewYearOverlay,
    morph_menu_open: bool,
    morph_t: f32,
    lens_editor_open: bool,

    diag: Arc<Mutex<ConnectionDiag>>,
    monitor: MonitorController,
    social: EmbeddedSocialHub,
    save_mgr: SafeSaveManager,
    snapshots: Vec<SnapshotInfo>,
    selected_snapshot: String,

    update_state: Arc<Mutex<UpdateUiState>>,
    update_cancel: Arc<AtomicBool>,
    startup_update_checked: bool,
    app_start: Instant,

    status_msg: String,
    safe_report_preview: String,
    show_report_modal: bool,
    monitor_window_5m: bool,
    show_monitor_overlay: bool,

    game_proc: Option<Child>,
    server_proc: Option<Child>,
    server_log: String,
    friend_input: String,
    last_frame: Instant,
    fps_ema: f32,
}

impl VisionApp {
    fn new(cc: &eframe::CreationContext<'_>) -> Self {
        install_vision_fonts(&cc.egui_ctx);
        if let Some(ref rs) = cc.wgpu_render_state {
            LiquidGlassPipeline::init(rs);
        }

        let data_dir = AtomicConfigStore::default_data_dir();
        let mut cfg_store = AtomicConfigStore::new(data_dir.join("launcher-config.json"));
        let loaded = cfg_store.load();
        let corrupted_cfg_notice = if loaded.corrupted_primary {
            Some(
                loaded
                    .error_message
                    .unwrap_or_else(|| "Файл настроек повреждён".into()),
            )
        } else {
            None
        };
        let cfg = loaded.config;

        let save_mgr = SafeSaveManager::new(data_dir.join("coop-snapshots"));
        let snapshots = save_mgr.list_snapshots();
        let selected_snapshot = snapshots.first().map(|s| s.name.clone()).unwrap_or_default();

        let social = EmbeddedSocialHub::new();
        social.start(
            if cfg.saved_username.is_empty() {
                "guest".into()
            } else {
                cfg.saved_username.clone()
            },
            cfg.display_name.clone(),
        );

        let intro = if cfg.show_intro {
            Some(RainIntro::new())
        } else {
            None
        };

        Self {
            cfg_store,
            cfg,
            corrupted_cfg_notice,
            active_tab: 0,
            tab_indicator_x: 0.0,
            tab_indicator_w: 84.0,
            intro,
            ny_overlay: NewYearOverlay::new(),
            morph_menu_open: false,
            morph_t: 0.0,
            lens_editor_open: false,
            diag: Arc::new(Mutex::new(ConnectionDiag::default())),
            monitor: MonitorController::new(),
            social,
            save_mgr,
            snapshots,
            selected_snapshot,
            update_state: Arc::new(Mutex::new(UpdateUiState::default())),
            update_cancel: Arc::new(AtomicBool::new(false)),
            startup_update_checked: false,
            app_start: Instant::now(),
            status_msg: String::new(),
            safe_report_preview: String::new(),
            show_report_modal: false,
            monitor_window_5m: false,
            show_monitor_overlay: false,
            game_proc: None,
            server_proc: None,
            server_log: "Сервер остановлен.\n".into(),
            friend_input: String::new(),
            last_frame: Instant::now(),
            fps_ema: 120.0,
        }
    }

    fn save_config_safe(&mut self) {
        if let Err(e) = self.cfg_store.save(&self.cfg) {
            self.status_msg = format!("Ошибка сохранения настроек: {}", e);
        }
    }

    fn launch_game(&mut self) {
        self.cfg.last_session_host = self.cfg.last_join_host.clone();
        self.cfg.last_session_port = self.cfg.last_join_port;
        self.cfg.last_session_utc = chrono::Utc::now().format("%Y-%m-%d %H:%M UTC").to_string();
        self.save_config_safe();

        let exe_candidate = if !self.cfg.vodka_dir.is_empty() {
            PathBuf::from(&self.cfg.vodka_dir).join("VODKA.exe")
        } else if !self.cfg.game_dir.is_empty() {
            PathBuf::from(&self.cfg.game_dir).join("GTA6.exe")
        } else {
            PathBuf::new()
        };

        if exe_candidate.exists() {
            match Command::new(&exe_candidate).spawn() {
                Ok(child) => {
                    self.game_proc = Some(child);
                    self.status_msg = format!("Запущено: {}", exe_candidate.display());
                }
                Err(e) => {
                    self.status_msg = format!("Ошибка запуска: {}", e);
                }
            }
        } else {
            self.status_msg = "Укажите папку форка или игры во вкладке «Моды» перед запуском.".into();
        }
    }

    fn toggle_server(&mut self) {
        if let Some(mut child) = self.server_proc.take() {
            let _ = child.kill();
            self.server_log.push_str("Сервер остановлен пользователем.\n");
            return;
        }
        let exe_dir = std::env::current_exe()
            .ok()
            .and_then(|p| p.parent().map(|d| d.to_path_buf()))
            .unwrap_or_else(|| PathBuf::from("."));
        let srv = exe_dir.join("server").join("revived-server.exe");
        if srv.exists() {
            match Command::new(&srv).spawn() {
                Ok(child) => {
                    self.server_proc = Some(child);
                    self.server_log
                        .push_str(&format!("Запущен {} на порту {}\n", srv.display(), self.cfg.host_port));
                }
                Err(e) => self.server_log.push_str(&format!("Ошибка запуска сервера: {}\n", e)),
            }
        } else {
            self.server_log.push_str("server/revived-server.exe не найден в папке лаунчера.\n");
        }
    }
}

impl Drop for VisionApp {
    fn drop(&mut self) {
        self.monitor.stop();
        self.social.stop();
        if let Some(mut c) = self.server_proc.take() {
            let _ = c.kill();
        }
    }
}

impl eframe::App for VisionApp {
    fn update(&mut self, ctx: &egui::Context, frame: &mut eframe::Frame) {
        let now = Instant::now();
        let dt = now.duration_since(self.last_frame).as_secs_f32().clamp(0.001, 0.1);
        self.last_frame = now;
        let inst_fps = (1.0 / dt).clamp(1.0, 240.0);
        self.fps_ema = self.fps_ema * 0.92 + inst_fps * 0.08;

        // Delay automatic GitHub update check by 2.2s so 120 FPS RainIntro has zero contention
        if !self.startup_update_checked && self.app_start.elapsed() >= Duration::from_millis(2200) {
            self.startup_update_checked = true;
            check_updates_async(Arc::clone(&self.update_state));
        }

        // Check if game/server child exited
        if let Some(ref mut c) = self.game_proc {
            if let Ok(Some(_)) = c.try_wait() {
                self.game_proc = None;
            }
        }
        if let Some(ref mut c) = self.server_proc {
            if let Ok(Some(_)) = c.try_wait() {
                self.server_proc = None;
            }
        }

        let minimized = ctx.input(|i| i.viewport().minimized.unwrap_or(false));
        let lang = Lang::from_code(&self.cfg.language);
        let pal = VisionPalette::for_theme(&self.cfg.theme_name);
        let rs = frame.wgpu_render_state();
        let low = self.cfg.low_effects_mode;
        let glass = self.cfg.glass.clone();

        // Apply dark VISION visuals
        let mut visuals = egui::Visuals::dark();
        visuals.panel_fill = pal.bg_window;
        visuals.window_fill = pal.bg_card;
        visuals.widgets.noninteractive.fg_stroke = Stroke::new(1.0, pal.text_main);
        visuals.selection.bg_fill = pal.primary;
        ctx.set_visuals(visuals);

        // Request 120 FPS continuous repaints when animations/snow/intro are active (and pause when minimized!)
        let intro_active = self.intro.as_ref().map(|i| !i.finished).unwrap_or(false);
        let snow_active = self.cfg.enable_new_year_decor && (self.cfg.enable_new_year_snow || self.cfg.enable_new_year_garland);
        if !minimized && (intro_active || (snow_active && !low) || self.monitor.is_running()) {
            ctx.request_repaint_after(Duration::from_micros(8333)); // 120 Hz pacing
        }

        // Top Bar: Brand + Version + FPS badge + RU/EN/UK + 9-tab Liquid Glass selector
        egui::TopBottomPanel::top("vision_top_bar")
            .frame(egui::Frame::none().fill(pal.bg_bar).inner_margin(egui::Margin::symmetric(16.0, 8.0)))
            .show(ctx, |ui| {
                ui.horizontal(|ui| {
                    ui.label(RichText::new("VI").size(20.0).strong().color(pal.primary));
                    ui.label(RichText::new(format!("VISION Launcher  v{}  (Rust · {:.0} FPS)", APP_VERSION, self.fps_ema)).size(13.5).color(pal.text_main));
                    ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                        for &(code, lbl) in &[("uk", "UA"), ("en", "EN"), ("ru", "RU")] {
                            let active = self.cfg.language.eq_ignore_ascii_case(code);
                            if liquid_button(ui, lbl, pal.primary, active, Vec2::new(46.0, 28.0), false, low, &glass, rs).clicked() {
                                self.cfg.language = code.into();
                                self.save_config_safe();
                            }
                        }
                    });
                });

                ui.add_space(6.0);
                // 9-tab Liquid Glass selector ribbon
                let tab_keys = [
                    "nav_play", "nav_coop", "nav_split", "nav_host", "nav_mods",
                    "nav_friends", "nav_account", "nav_settings", "nav_monitor",
                ];
                ui.horizontal_wrapped(|ui| {
                    for (idx, key) in tab_keys.iter().enumerate() {
                        let active = self.active_tab == idx;
                        let resp = liquid_button(
                            ui,
                            tr(lang, key),
                            pal.primary,
                            active,
                            Vec2::new(84.0, 32.0),
                            false,
                            low,
                            &glass,
                            rs,
                        );
                        if active {
                            let k = 1.0 - (-22.0 * dt).exp();
                            self.tab_indicator_x += (resp.rect.min.x - self.tab_indicator_x) * k;
                            self.tab_indicator_w += (resp.rect.width() - self.tab_indicator_w) * k;
                        }
                        if resp.clicked() {
                            self.active_tab = idx;
                        }
                    }
                });
            });

        // Bottom Footer Bar: Local IP + Account + Update Status + Streamer Mode + Check Updates + Cancel
        egui::TopBottomPanel::bottom("vision_footer")
            .frame(egui::Frame::none().fill(pal.bg_bar).inner_margin(egui::Margin::symmetric(16.0, 8.0)))
            .show(ctx, |ui| {
                let sm = self.cfg.streamer_mode;
                let snap = self.monitor.state.lock().unwrap().clone();
                let upd = self.update_state.lock().unwrap().clone();

                ui.horizontal(|ui| {
                    let ip_txt = if !snap.local_tailscale_ip.is_empty() {
                        format!("{} (Tailscale)", StreamerPrivacy::mask_ip(&snap.local_tailscale_ip, sm))
                    } else if !snap.local_radmin_ip.is_empty() {
                        format!("{} (Radmin)", StreamerPrivacy::mask_ip(&snap.local_radmin_ip, sm))
                    } else if !snap.local_lan_ip.is_empty() {
                        format!("{} (LAN)", StreamerPrivacy::mask_ip(&snap.local_lan_ip, sm))
                    } else {
                        "Сеть: локально".into()
                    };
                    ui.label(RichText::new(ip_txt).color(pal.accent_green).size(12.5));
                    ui.separator();
                    ui.label(RichText::new(StreamerPrivacy::mask_user(&self.cfg.display_name, sm)).color(pal.text_main).size(12.5));
                    ui.separator();
                    let upd_col = if upd.is_error {
                        pal.accent_coral
                    } else if upd.available_version.is_some() {
                        pal.accent_green
                    } else {
                        pal.text_sub
                    };
                    ui.label(RichText::new(&upd.status_text).color(upd_col).size(12.0));

                    ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                        // Check Updates / Download Update button + Cancel
                        if upd.busy {
                            if liquid_button(ui, tr(lang, "upd_cancel"), pal.accent_coral, true, Vec2::new(88.0, 30.0), false, low, &glass, rs).clicked() {
                                self.update_cancel.store(true, Ordering::SeqCst);
                            }
                        }
                        let upd_btn_lbl = if upd.busy {
                            format!("{} {:.0}%", upd.stage, upd.percent)
                        } else if let Some(ref v) = upd.available_version {
                            format!("⬇ Обновить до v{}", v)
                        } else {
                            tr(lang, "upd_check").to_string()
                        };
                        if liquid_button(
                            ui,
                            &upd_btn_lbl,
                            pal.primary,
                            upd.available_version.is_some(),
                            Vec2::new(190.0, 32.0),
                            false,
                            low,
                            &glass,
                            rs,
                        )
                        .clicked()
                            && !upd.busy
                        {
                            if upd.available_version.is_some() {
                                let dir = std::env::current_exe()
                                    .ok()
                                    .and_then(|p| p.parent().map(|d| d.to_path_buf()))
                                    .unwrap_or_else(|| PathBuf::from("."));
                                download_and_stage_update_async(
                                    Arc::clone(&self.update_state),
                                    Arc::clone(&self.update_cancel),
                                    dir,
                                );
                            } else {
                                check_updates_async(Arc::clone(&self.update_state));
                            }
                        }

                        // Streamer Mode quick toggle button
                        let sm_lbl = if sm { tr(lang, "streamer_on") } else { tr(lang, "streamer_off") };
                        if liquid_button(ui, sm_lbl, pal.accent_coral, sm, Vec2::new(124.0, 32.0), false, low, &glass, rs).clicked() {
                            self.cfg.streamer_mode = !self.cfg.streamer_mode;
                            self.save_config_safe();
                        }
                    });
                });
            });

        // Central Scrollable Content Panel
        let mut config_dirty = false;
        let mut request_diag = false;
        let mut request_launch_game = false;
        let mut request_toggle_server = false;
        let mut request_restore_cfg = false;
        let diag_snapshot = self.diag.lock().unwrap().clone();

        egui::CentralPanel::default()
            .frame(egui::Frame::none().fill(pal.bg_window).inner_margin(egui::Margin::same(16.0)))
            .show(ctx, |ui| {
                // P0 Corrupted config recovery banner (never silently reset!)
                if let Some(ref err) = self.corrupted_cfg_notice.clone() {
                    egui::Frame::none()
                        .fill(Color32::from_rgba_unmultiplied(120, 32, 38, 220))
                        .rounding(Rounding::same(10.0))
                        .inner_margin(egui::Margin::same(10.0))
                        .show(ui, |ui| {
                            ui.horizontal(|ui| {
                                ui.label(RichText::new(format!("⚠ Повреждена конфигурация: {}", err)).color(Color32::WHITE));
                                if ui.button("Восстановить из .bak").clicked() {
                                    request_restore_cfg = true;
                                }
                                if ui.button("Скрыть").clicked() {
                                    self.corrupted_cfg_notice = None;
                                }
                            });
                        });
                    ui.add_space(6.0);
                }

                if !self.status_msg.is_empty() {
                    ui.label(RichText::new(&self.status_msg).color(pal.accent_green).size(12.5));
                    ui.add_space(4.0);
                }

                egui::ScrollArea::vertical().show(ui, |ui| {
                    let mut shared = UiShared {
                        cfg: &mut self.cfg,
                        lang,
                        pal: &pal,
                        rs,
                        diag: &diag_snapshot,
                        monitor: &self.monitor,
                        social: &self.social,
                        save_mgr: &self.save_mgr,
                        snapshots: &mut self.snapshots,
                        selected_snapshot: &mut self.selected_snapshot,
                        status_msg: &mut self.status_msg,
                        safe_report_preview: &mut self.safe_report_preview,
                        show_report_modal: &mut self.show_report_modal,
                        monitor_window_5m: &mut self.monitor_window_5m,
                        show_monitor_overlay: &mut self.show_monitor_overlay,
                        game_running: self.game_proc.is_some(),
                        server_running: self.server_proc.is_some(),
                        server_log: &mut self.server_log,
                        friend_input: &mut self.friend_input,
                        config_dirty: &mut config_dirty,
                        request_diag: &mut request_diag,
                        request_launch_game: &mut request_launch_game,
                        request_toggle_server: &mut request_toggle_server,
                        request_restore_cfg: &mut request_restore_cfg,
                    };
                    draw_tab(ui, self.active_tab, &mut shared);
                });
            });

        if config_dirty {
            self.save_config_safe();
        }
        if request_diag {
            run_3stage_diag_async(
                self.cfg.last_join_host.clone(),
                self.cfg.last_join_port,
                Arc::clone(&self.diag),
            );
        }
        if request_launch_game {
            self.launch_game();
        }
        if request_toggle_server {
            self.toggle_server();
        }
        if request_restore_cfg {
            match self.cfg_store.restore_from_backup() {
                Ok(restored) => {
                    self.cfg = restored;
                    self.corrupted_cfg_notice = None;
                    self.status_msg = "Конфигурация успешно восстановлена из .bak".into();
                }
                Err(e) => self.status_msg = e,
            }
        }

        // Morphing Liquid Glass Bottom-Center Menu (••• <-> ×)
        let target_m = if self.morph_menu_open { 1.0 } else { 0.0 };
        self.morph_t += (target_m - self.morph_t) * (1.0 - (-16.0 * dt).exp());
        if (self.morph_t - target_m).abs() > 0.005 {
            ctx.request_repaint();
        }
        egui::Area::new(egui::Id::new("morph_glass_menu"))
            .anchor(egui::Align2::CENTER_BOTTOM, Vec2::new(0.0, -52.0))
            .order(egui::Order::Foreground)
            .show(ctx, |ui| {
                let w = 44.0 + 176.0 * self.morph_t;
                let h = 44.0 + 160.0 * self.morph_t;
                let (rect, _) = ui.allocate_exact_size(Vec2::new(w, h), egui::Sense::hover());
                paint_gpu_glass_capsule(ui.painter(), rect, 22.0, 0.92, pal.primary, &glass, low, rs);

                if self.morph_t > 0.72 {
                    let inner = Rect::from_min_max(rect.min + Vec2::new(14.0, 14.0), rect.max - Vec2::new(14.0, 48.0));
                    ui.allocate_new_ui(egui::UiBuilder::new().max_rect(inner), |ui| {
                        ui.vertical_centered(|ui| {
                            if liquid_button(ui, tr(lang, "nav_account"), pal.primary, false, Vec2::new(180.0, 32.0), false, low, &glass, rs).clicked() {
                                self.active_tab = 6;
                                self.morph_menu_open = false;
                            }
                            if liquid_button(ui, tr(lang, "lens_editor"), pal.primary, false, Vec2::new(180.0, 32.0), false, low, &glass, rs).clicked() {
                                self.lens_editor_open = true;
                                self.morph_menu_open = false;
                            }
                            if liquid_button(ui, tr(lang, "nav_settings"), pal.primary, false, Vec2::new(180.0, 32.0), false, low, &glass, rs).clicked() {
                                self.active_tab = 7;
                                self.morph_menu_open = false;
                            }
                        });
                    });
                }

                let btn_rect = Rect::from_center_size(Pos2::new(rect.center().x, rect.max.y - 22.0), Vec2::new(40.0, 40.0));
                let resp = ui.interact(btn_rect, egui::Id::new("morph_trigger"), egui::Sense::click());
                if resp.clicked() {
                    self.morph_menu_open = !self.morph_menu_open;
                }
                ui.painter().text(
                    btn_rect.center(),
                    egui::Align2::CENTER_CENTER,
                    if self.morph_t > 0.5 { "×" } else { "•••" },
                    egui::FontId::proportional(16.0),
                    pal.text_main,
                );
            });

        // Liquid Glass Lens Editor window
        let mut lens_dirty = false;
        draw_lens_editor_window(ctx, &mut self.lens_editor_open, &mut self.cfg, &pal, rs, &mut lens_dirty);
        if lens_dirty {
            self.save_config_safe();
        }

        // Safe Issue Report Modal (Feature C)
        if self.show_report_modal {
            let mut open = self.show_report_modal;
            egui::Window::new(pick(lang, "Безопасный отчёт о проблеме", "Safe Issue Report", "Безпечний звіт"))
                .open(&mut open)
                .default_size([520.0, 320.0])
                .show(ctx, |ui| {
                    ui.label(RichText::new("Все IP, токены, пароли и личные пути удалены. Никакой автоматической отправки.").color(pal.accent_green));
                    ui.add(egui::TextEdit::multiline(&mut self.safe_report_preview).desired_rows(12).desired_width(f32::INFINITY));
                    if ui.button("Копировать отчёт").clicked() {
                        ui.output_mut(|o| o.copied_text = self.safe_report_preview.clone());
                    }
                });
            self.show_report_modal = open;
        }

        // Compact VISION Monitor Floating Overlay
        if self.show_monitor_overlay {
            let snap = self.monitor.state.lock().unwrap().clone();
            egui::Area::new(egui::Id::new("vision_mon_overlay"))
                .anchor(egui::Align2::RIGHT_TOP, Vec2::new(-14.0, 96.0))
                .order(egui::Order::Foreground)
                .show(ctx, |ui| {
                    egui::Frame::none()
                        .fill(Color32::from_rgba_unmultiplied(6, 22, 16, 220))
                        .stroke(Stroke::new(1.0, pal.border_glass))
                        .rounding(Rounding::same(12.0))
                        .inner_margin(egui::Margin::same(10.0))
                        .show(ui, |ui| {
                            let rtt = snap.current_rtt_ms.map(|v| format!("{:.0} ms", v)).unwrap_or_else(|| "T/O".into());
                            ui.label(RichText::new(format!("VISION Monitor  |  RTT: {}  |  Loss: {:.0}%", rtt, snap.packet_loss_pct)).strong().size(12.0));
                            ui.label(RichText::new(format!("CPU: {:.0}%  |  RAM: {:.1}G  |  GPU: {}", snap.cpu_pct, snap.ram_used_gb, snap.gpu_pct.map(|g| format!("{:.0}%", g)).unwrap_or_else(|| "—".into()))).size(11.5).color(pal.text_sub));
                        });
                });
        }

        // 120 FPS New Year Overlay (Snow + Snowdrift + Top Garland)
        if self.cfg.enable_new_year_decor {
            let screen_rect = ctx.screen_rect();
            let layer = ctx.layer_painter(egui::LayerId::new(egui::Order::Foreground, egui::Id::new("ny_overlay")));
            self.ny_overlay.update_and_paint(
                &layer,
                screen_rect,
                dt,
                self.cfg.enable_new_year_snow,
                self.cfg.enable_new_year_garland,
                &self.cfg.snow_mode,
                minimized,
            );
        }

        // 120 FPS RainIntro Splash Screen Overlay (click or Escape to skip)
        if let Some(ref mut intro) = self.intro {
            if !intro.finished {
                if ctx.input(|i| i.key_pressed(egui::Key::Escape) || i.pointer.any_click()) {
                    intro.skip();
                } else {
                    let screen_rect = ctx.screen_rect();
                    let layer = ctx.layer_painter(egui::LayerId::new(egui::Order::Tooltip, egui::Id::new("rain_intro")));
                    intro.paint(ctx, &layer, screen_rect);
                }
            }
        }
    }
}

fn load_app_icon() -> Option<egui::IconData> {
    let bytes = include_bytes!("../assets/revi-icon.png");
    let img = image::load_from_memory(bytes).ok()?.to_rgba8();
    let (w, h) = img.dimensions();
    Some(egui::IconData {
        rgba: img.into_raw(),
        width: w,
        height: h,
    })
}

fn main() -> eframe::Result<()> {
    let _timer_guard = TimerBoostGuard::new();

    let mut vp = egui::ViewportBuilder::default()
        .with_title(format!("VISION Launcher v{}", APP_VERSION))
        .with_inner_size([1280.0, 740.0])
        .with_min_inner_size([980.0, 620.0]);
    if let Some(icon) = load_app_icon() {
        vp = vp.with_icon(Arc::new(icon));
    }

    let options = eframe::NativeOptions {
        viewport: vp,
        renderer: eframe::Renderer::Wgpu,
        vsync: false, // Unlocks 120 FPS on 60Hz+ displays with our 1ms WinMM timer + 8.33ms pacing
        ..Default::default()
    };

    eframe::run_native(
        "VISION Launcher",
        options,
        Box::new(|cc| Ok(Box::new(VisionApp::new(cc)))),
    )
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::fs;

    #[test]
    fn test_safe_save_manager_5_snapshots_restore_oldest() {
        let dir = std::env::temp_dir().join(format!("vision-rust-save-test-{}", chrono::Utc::now().timestamp_millis()));
        let live = dir.join("live");
        let snaps = dir.join("snaps");
        fs::create_dir_all(&live).unwrap();
        let mgr = SafeSaveManager::new(snaps.clone());

        // Create 5 synthetic snapshots
        let mut names = Vec::new();
        for i in 1..=5 {
            fs::write(live.join("slot.sav"), format!("save-version-{}", i)).unwrap();
            let p = mgr.create_snapshot(&live, &format!("snap{:02}", i), None).unwrap();
            names.push(p.file_name().unwrap().to_string_lossy().to_string());
            std::thread::sleep(Duration::from_millis(12));
        }
        // Modify live to v6, then restore oldest (snap01)
        fs::write(live.join("slot.sav"), "save-version-6").unwrap();
        let oldest = &names[0];
        let res = mgr.restore_snapshot(oldest, &live).unwrap();
        assert!(res.contains("Восстановлено 1 файлов"));
        assert_eq!(fs::read_to_string(live.join("slot.sav")).unwrap(), "save-version-1");
        let _ = fs::remove_dir_all(&dir);
    }

    #[test]
    fn test_atomic_config_corrupt_recovery_and_skip_unchanged() {
        let dir = std::env::temp_dir().join(format!("vision-rust-cfg-test-{}", chrono::Utc::now().timestamp_millis()));
        fs::create_dir_all(&dir).unwrap();
        let path = dir.join("launcher-config.json");
        let mut store = AtomicConfigStore::new(path.clone());

        let mut cfg = LauncherConfig::default();
        cfg.display_name = "RustPlayer".into();
        assert_eq!(store.save(&cfg).unwrap(), true);
        // Second identical save must skip disk I/O
        assert_eq!(store.save(&cfg).unwrap(), false);

        // Save a second change so .bak holds valid config
        cfg.host_port = 8888;
        assert_eq!(store.save(&cfg).unwrap(), true);
        assert!(store.backup_path.exists());

        // Corrupt primary JSON
        fs::write(&path, "{broken json!!!").unwrap();
        let loaded = store.load();
        assert!(loaded.corrupted_primary);
        assert!(loaded.backup_available);

        // Restore from backup
        let restored = store.restore_from_backup().unwrap();
        assert_eq!(restored.display_name, "RustPlayer");
        let _ = fs::remove_dir_all(&dir);
    }

    #[test]
    fn test_streamer_privacy_redaction() {
        let raw = "Host 100.122.129.110:7777 token ghp_secret123456 code 5B45-FC2E-2446";
        let clean = StreamerPrivacy::redact_sensitive(raw);
        assert!(!clean.contains("100.122.129.110"));
        assert!(!clean.contains("ghp_secret123456"));
        assert!(!clean.contains("5B45-FC2E-2446"));
    }

    #[test]
    fn test_authorized_https_updater_guard() {
        assert!(services::is_authorized_https_url("https://github.com/strogoplugg/VIsion/releases/download/VIsion/VIsion.exe"));
        assert!(!services::is_authorized_https_url("http://192.168.1.5/evil.exe"));
        assert!(!services::is_authorized_https_url("https://evil.example.com/VIsion.exe"));
    }
}
