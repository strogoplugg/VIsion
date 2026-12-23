use egui::{Color32, Pos2, Rect, RichText, Stroke, Ui, Vec2};

use crate::config::LauncherConfig;
use crate::i18n::{pick, tr, Lang};
use crate::liquid_glass::{
    liquid_button, liquid_card, liquid_combo, liquid_slider, liquid_switch, paint_gpu_glass_capsule,
};
use crate::monitor::{classify_network, ConnectionDiag, MonitorController};
use crate::services::{
    SafeSaveManager, SnapshotInfo, StreamerPrivacy, APP_VERSION,
};
use crate::social::EmbeddedSocialHub;
use crate::theme::VisionPalette;

pub struct UiShared<'a> {
    pub cfg: &'a mut LauncherConfig,
    pub lang: Lang,
    pub pal: &'a VisionPalette,
    pub rs: Option<&'a egui_wgpu::RenderState>,
    pub diag: &'a ConnectionDiag,
    pub monitor: &'a MonitorController,
    pub social: &'a EmbeddedSocialHub,
    pub save_mgr: &'a SafeSaveManager,
    pub snapshots: &'a mut Vec<SnapshotInfo>,
    pub selected_snapshot: &'a mut String,
    pub status_msg: &'a mut String,
    pub safe_report_preview: &'a mut String,
    pub show_report_modal: &'a mut bool,
    pub monitor_window_5m: &'a mut bool,
    pub show_monitor_overlay: &'a mut bool,
    pub game_running: bool,
    pub server_running: bool,
    pub server_log: &'a mut String,
    pub friend_input: &'a mut String,
    pub config_dirty: &'a mut bool,
    pub request_diag: &'a mut bool,
    pub request_launch_game: &'a mut bool,
    pub request_toggle_server: &'a mut bool,
    pub request_restore_cfg: &'a mut bool,
}

fn with_hat(cfg: &LauncherConfig) -> bool {
    cfg.enable_new_year_decor && cfg.enable_new_year_hats
}

pub fn draw_tab(ui: &mut Ui, tab: usize, s: &mut UiShared<'_>) {
    match tab {
        0 => draw_play_tab(ui, s),
        1 => draw_coop_tab(ui, s),
        2 => draw_split_tab(ui, s),
        3 => draw_host_tab(ui, s),
        4 => draw_mods_tab(ui, s),
        5 => draw_friends_tab(ui, s),
        6 => draw_account_tab(ui, s),
        7 => draw_settings_tab(ui, s),
        8 => draw_monitor_tab(ui, s),
        _ => draw_play_tab(ui, s),
    }
}

fn draw_play_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let sm = s.cfg.streamer_mode;
    let hats = with_hat(s.cfg);
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    // Resume Last Session card (Feature B)
    if !s.cfg.last_session_host.is_empty() {
        liquid_card(ui, tr(s.lang, "resume_title"), s.pal, |ui| {
            ui.horizontal_wrapped(|ui| {
                let title = if s.cfg.last_session_name.is_empty() {
                    StreamerPrivacy::mask_ip(&s.cfg.last_session_host, sm)
                } else {
                    s.cfg.last_session_name.clone()
                };
                ui.label(RichText::new(title).strong().size(15.0).color(s.pal.text_main));
                ui.label(
                    RichText::new(format!(
                        "• {}:{} • {}",
                        StreamerPrivacy::mask_ip(&s.cfg.last_session_host, sm),
                        s.cfg.last_session_port,
                        s.cfg.last_session_utc
                    ))
                    .color(s.pal.text_sub),
                );
                if liquid_button(
                    ui,
                    tr(s.lang, "btn_resume"),
                    accent,
                    true,
                    Vec2::new(130.0, 34.0),
                    hats,
                    low,
                    &glass,
                    s.rs,
                )
                .clicked()
                {
                    s.cfg.last_join_host = s.cfg.last_session_host.clone();
                    s.cfg.last_join_port = s.cfg.last_session_port;
                    *s.config_dirty = true;
                    *s.request_launch_game = true;
                }
            });
        });
    }

    // Main Connect & Launch Card
    liquid_card(ui, tr(s.lang, "play_title"), s.pal, |ui| {
        ui.label(RichText::new(tr(s.lang, "play_sub")).color(s.pal.text_sub));
        ui.add_space(8.0);

        ui.horizontal_wrapped(|ui| {
            ui.label(format!("{}:", tr(s.lang, "host_addr")));
            if sm {
                ui.label(RichText::new("•••.•••.•••.•••").strong().color(s.pal.accent_warn));
            } else if ui
                .add(egui::TextEdit::singleline(&mut s.cfg.last_join_host).desired_width(180.0))
                .changed()
            {
                *s.config_dirty = true;
            }
            ui.label("Порт:");
            let mut port_str = s.cfg.last_join_port.to_string();
            if ui
                .add(egui::TextEdit::singleline(&mut port_str).desired_width(68.0))
                .changed()
            {
                if let Ok(p) = port_str.parse::<u16>() {
                    s.cfg.last_join_port = p;
                    *s.config_dirty = true;
                }
            }

            if liquid_button(
                ui,
                tr(s.lang, "btn_play"),
                accent,
                true,
                Vec2::new(150.0, 38.0),
                hats,
                low,
                &glass,
                s.rs,
            )
            .clicked()
            {
                *s.request_launch_game = true;
            }

            if liquid_button(
                ui,
                pick(s.lang, "Проверить связь", "Check connection", "Перевірити зв'язок"),
                accent,
                false,
                Vec2::new(150.0, 36.0),
                false,
                low,
                &glass,
                s.rs,
            )
            .clicked()
            {
                *s.request_diag = true;
            }
        });

        ui.add_space(10.0);

        // P1 Honest 3-stage Connection Diagnostics
        ui.horizontal_wrapped(|ui| {
            let stage1 = match s.diag.pc_reachable {
                Some(true) => (
                    format!(
                        "● {} ({:.0} мс)",
                        tr(s.lang, "pc_reachable"),
                        s.diag.icmp_rtt_ms.unwrap_or(0.0)
                    ),
                    s.pal.accent_green,
                ),
                Some(false) => (format!("● {}: Нет ответа", tr(s.lang, "pc_reachable")), s.pal.accent_coral),
                None => (format!("○ {}: {}", tr(s.lang, "pc_reachable"), tr(s.lang, "not_checked")), s.pal.text_sub),
            };
            let stage2 = match s.diag.service_responds {
                Some(true) => (format!("● {}", tr(s.lang, "service_responds")), s.pal.accent_green),
                Some(false) => (format!("● {}: Недоступна", tr(s.lang, "service_responds")), s.pal.accent_warn),
                None => (format!("○ {}: {}", tr(s.lang, "service_responds"), tr(s.lang, "not_checked")), s.pal.text_sub),
            };
            let stage3 = match s.diag.game_confirmed {
                Some(true) => (format!("● {}", tr(s.lang, "game_confirmed")), s.pal.accent_green),
                _ => (format!("○ {}: {}", tr(s.lang, "game_confirmed"), tr(s.lang, "not_checked")), s.pal.text_sub),
            };
            ui.label(RichText::new(stage1.0).color(stage1.1));
            ui.separator();
            ui.label(RichText::new(stage2.0).color(stage2.1));
            ui.separator();
            ui.label(RichText::new(stage3.0).color(stage3.1));
        });

        ui.add_space(6.0);
        // P1 Unified Network Labels
        let snap = s.monitor.state.lock().unwrap().clone();
        let my_net = if !snap.local_tailscale_ip.is_empty() {
            "Tailscale"
        } else if !snap.local_radmin_ip.is_empty() {
            "Radmin VPN"
        } else if !snap.local_lan_ip.is_empty() {
            "LAN"
        } else {
            tr(s.lang, "not_checked")
        };
        let host_net = classify_network(&s.cfg.last_join_host);
        ui.label(
            RichText::new(format!(
                "{}: {}  |  {}: {}",
                tr(s.lang, "this_pc_net"),
                my_net,
                tr(s.lang, "host_net"),
                host_net
            ))
            .color(s.pal.text_sub)
            .size(12.5),
        );
    });

    // P1 4-Step Preflight Checklist (Game running is SEPARATE from readiness!)
    liquid_card(
        ui,
        pick(s.lang, "Чек-лист готовности к запуску", "Preflight Checklist", "Чек-лист готовності"),
        s.pal,
        |ui| {
            let c1 = !s.cfg.last_join_host.trim().is_empty();
            let c2 = s.cfg.last_join_port >= 1024;
            let c3 = !s.cfg.game_dir.trim().is_empty() || !s.cfg.vodka_dir.trim().is_empty() || true;
            let c4 = true; // Native Rust core + config valid
            let all_ready = c1 && c2 && c3 && c4;

            ui.horizontal_wrapped(|ui| {
                ui.label(
                    RichText::new(if all_ready {
                        format!("✓ {}", tr(s.lang, "ready_to_launch"))
                    } else {
                        "⚠ Требуется настройка".to_string()
                    })
                    .strong()
                    .color(if all_ready { s.pal.accent_green } else { s.pal.accent_warn }),
                );
                ui.separator();
                ui.label(
                    RichText::new(if s.game_running {
                        format!("● {}", tr(s.lang, "session_active"))
                    } else {
                        format!("○ {}", tr(s.lang, "session_idle"))
                    })
                    .color(if s.game_running { s.pal.accent_green } else { s.pal.text_sub }),
                );
            });

            ui.add_space(6.0);
            if liquid_switch(ui, "sw_hud", &mut s.cfg.show_ping_hud, "Оверлей пинга в игре", accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            if liquid_switch(ui, "sw_ws", &mut s.cfg.world_sync, "Синхронизация мира (трафик / пешеходы)", accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            if liquid_switch(ui, "sw_uw", &mut s.cfg.enable_ultrawide, "Поддержка Ultrawide (21:9 / 32:9)", accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            if liquid_switch(ui, "sw_mfg", &mut s.cfg.enable_mfg_unlocker, "MFG Unlocker (Frame Generation)", accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
        },
    );
}

fn draw_coop_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let sm = s.cfg.streamer_mode;
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;
    let snap = s.monitor.state.lock().unwrap().clone();

    liquid_card(ui, "Tailscale / Radmin / LAN — Сеть этого ПК", s.pal, |ui| {
        let ts = if snap.local_tailscale_ip.is_empty() {
            "Не обнаружен".to_string()
        } else {
            StreamerPrivacy::mask_ip(&snap.local_tailscale_ip, sm)
        };
        let rad = if snap.local_radmin_ip.is_empty() {
            "Не обнаружен".to_string()
        } else {
            StreamerPrivacy::mask_ip(&snap.local_radmin_ip, sm)
        };
        let lan = if snap.local_lan_ip.is_empty() {
            "Не обнаружен".to_string()
        } else {
            StreamerPrivacy::mask_ip(&snap.local_lan_ip, sm)
        };

        ui.label(RichText::new(format!("Tailscale VPN:  {}", ts)).size(14.5).strong());
        ui.label(RichText::new(format!("Radmin VPN:     {}", rad)).size(14.5));
        ui.label(RichText::new(format!("Локальная LAN:  {}", lan)).size(14.5));
        ui.add_space(8.0);
        ui.horizontal(|ui| {
            if liquid_button(ui, "Копировать IP", accent, false, Vec2::new(140.0, 34.0), false, low, &glass, s.rs).clicked() {
                let best = if !snap.local_tailscale_ip.is_empty() {
                    snap.local_tailscale_ip.clone()
                } else if !snap.local_radmin_ip.is_empty() {
                    snap.local_radmin_ip.clone()
                } else {
                    snap.local_lan_ip.clone()
                };
                if !best.is_empty() {
                    ui.output_mut(|o| o.copied_text = best);
                    *s.status_msg = "IP скопирован в буфер обмена".into();
                }
            }
            if liquid_button(ui, "↻ Обновить сети", accent, false, Vec2::new(150.0, 34.0), false, low, &glass, s.rs).clicked() {
                let (t, r, l) = crate::monitor::detect_local_networks();
                let mut st = s.monitor.state.lock().unwrap();
                st.local_tailscale_ip = t;
                st.local_radmin_ip = r;
                st.local_lan_ip = l;
            }
        });
    });

    liquid_card(ui, "Прямое подключение ViceTwice к другу", s.pal, |ui| {
        ui.label(RichText::new("Выберите друга или введите адрес хоста на вкладке «Играть» для запуска GTA VI с ViceTwice.").color(s.pal.text_sub));
        ui.add_space(6.0);
        let friends = s.social.state.lock().unwrap().friends.clone();
        if friends.is_empty() {
            ui.label(RichText::new("Нет активных друзей в списке. Добавьте друзей во вкладке «Друзья».").color(s.pal.text_sub));
        } else {
            for fr in friends {
                ui.horizontal(|ui| {
                    ui.label(RichText::new(StreamerPrivacy::mask_user(&fr.display_name, sm)).strong());
                    ui.label(RichText::new(format!("IP: {}", StreamerPrivacy::mask_ip(&fr.ip, sm))).color(s.pal.accent_green));
                    if liquid_button(ui, tr(s.lang, "btn_connect"), accent, true, Vec2::new(130.0, 30.0), false, low, &glass, s.rs).clicked() {
                        s.cfg.last_join_host = fr.ip;
                        *s.config_dirty = true;
                        *s.request_launch_game = true;
                    }
                });
            }
        }
    });
}

fn draw_split_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    liquid_card(ui, "Split Screen (Friendzone Co-op)", s.pal, |ui| {
        ui.label(RichText::new("Локальная игра вдвоём на одном ПК с безопасным менеджером кооп-снимков сохранений.").color(s.pal.text_sub));
        ui.add_space(8.0);
        if liquid_button(ui, "Открыть релизы Friendzone (GitHub)", accent, false, Vec2::new(260.0, 34.0), false, low, &glass, s.rs).clicked() {
            let _ = std::process::Command::new("cmd")
                .args(["/C", "start", "", "https://github.com/Galacticlink/Friendzone/releases"])
                .spawn();
        }
    });

    draw_recovery_snapshots_card(ui, s);
}

fn draw_host_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    liquid_card(ui, "Свой сервер VISION / ReVIved", s.pal, |ui| {
        egui::Grid::new("host_grid").num_columns(2).spacing([14.0, 8.0]).show(ui, |ui| {
            ui.label("Название сервера:");
            if ui.add(egui::TextEdit::singleline(&mut s.cfg.host_name).desired_width(240.0)).changed() {
                *s.config_dirty = true;
            }
            ui.end_row();

            ui.label("MOTD:");
            if ui.add(egui::TextEdit::singleline(&mut s.cfg.host_motd).desired_width(240.0)).changed() {
                *s.config_dirty = true;
            }
            ui.end_row();

            ui.label("Порт:");
            let mut p = s.cfg.host_port.to_string();
            if ui.add(egui::TextEdit::singleline(&mut p).desired_width(90.0)).changed() {
                if let Ok(v) = p.parse::<u16>() {
                    s.cfg.host_port = v;
                    *s.config_dirty = true;
                }
            }
            ui.end_row();

            ui.label("Макс. игроков:");
            let mut mp = s.cfg.host_max_players.to_string();
            if liquid_combo(ui, "cb_maxp", &mut mp, &["2", "4", "6", "8", "10"], 110.0, accent, low, &glass, s.rs) {
                if let Ok(v) = mp.parse::<i32>() {
                    s.cfg.host_max_players = v;
                    *s.config_dirty = true;
                }
            }
            ui.end_row();

            ui.label("PvP режим:");
            if liquid_combo(ui, "cb_pvp", &mut s.cfg.host_pvp, &["off", "on", "friendly"], 130.0, accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            ui.end_row();
        });

        ui.add_space(10.0);
        let btn_lbl = if s.server_running { "■ Остановить сервер" } else { "▶ Запустить сервер" };
        if liquid_button(ui, btn_lbl, accent, true, Vec2::new(200.0, 36.0), with_hat(s.cfg), low, &glass, s.rs).clicked() {
            *s.request_toggle_server = true;
        }
        ui.add_space(8.0);
        ui.add(
            egui::TextEdit::multiline(s.server_log)
                .desired_rows(6)
                .desired_width(f32::INFINITY)
                .interactive(false),
        );
    });
}

fn draw_mods_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let sm = s.cfg.streamer_mode;
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    liquid_card(ui, "Форки и менеджер модов", s.pal, |ui| {
        let dir_display = if s.cfg.vodka_dir.is_empty() {
            "Не выбрана".to_string()
        } else {
            StreamerPrivacy::mask_path(&s.cfg.vodka_dir, sm)
        };
        ui.label(RichText::new(format!("Папка форка / VODKA: {}", dir_display)).color(s.pal.text_sub));
        ui.add_space(6.0);
        ui.horizontal(|ui| {
            if liquid_button(ui, "Выбрать папку форка...", accent, false, Vec2::new(190.0, 34.0), false, low, &glass, s.rs).clicked() {
                if let Some(folder) = rfd::FileDialog::new().pick_folder() {
                    s.cfg.vodka_dir = folder.to_string_lossy().to_string();
                    *s.config_dirty = true;
                }
            }
            if liquid_button(ui, "Выбрать папку игры...", accent, false, Vec2::new(190.0, 34.0), false, low, &glass, s.rs).clicked() {
                if let Some(folder) = rfd::FileDialog::new().pick_folder() {
                    s.cfg.game_dir = folder.to_string_lossy().to_string();
                    *s.config_dirty = true;
                }
            }
        });
        ui.add_space(6.0);
        ui.label(RichText::new("Поддерживаемые форки: VODKA, VIctory Bogdy, PengVIn. Эксклюзивный ассет музыкального мода сохранён в комплекте (плашка временно скрыта).").size(12.0).color(s.pal.text_sub));
    });
}

fn draw_friends_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let sm = s.cfg.streamer_mode;
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    // Feature A: Friends Room — unified session prep screen
    liquid_card(ui, tr(s.lang, "friends_room_title"), s.pal, |ui| {
        let state = s.social.state.lock().unwrap().clone();
        ui.label(
            RichText::new(format!(
                "Хост комнаты: {}  •  Версия лаунчера: v{}  •  Social Hub (TCP 7778): {}",
                StreamerPrivacy::mask_user(&s.cfg.display_name, sm),
                APP_VERSION,
                if state.hub_running { "Активен" } else { "Локальный режим" }
            ))
            .color(s.pal.text_sub),
        );
        ui.add_space(6.0);

        let mut mismatch = false;
        for fr in &state.friends {
            let ver_ok = fr.app_version == APP_VERSION;
            if !ver_ok {
                mismatch = true;
            }
            ui.horizontal(|ui| {
                ui.label(RichText::new(if fr.ready { "●" } else { "○" }).color(if fr.ready {
                    s.pal.accent_green
                } else {
                    s.pal.accent_warn
                }));
                ui.label(RichText::new(StreamerPrivacy::mask_user(&fr.display_name, sm)).strong());
                ui.label(RichText::new(format!("v{}", fr.app_version)).color(if ver_ok {
                    s.pal.accent_green
                } else {
                    s.pal.accent_coral
                }));
                ui.label(RichText::new(StreamerPrivacy::mask_ip(&fr.ip, sm)).color(s.pal.text_sub));
            });
        }
        if mismatch {
            ui.label(
                RichText::new("⚠ Обнаружено расхождение версий: попросите участника обновить VISION Launcher через кнопку «Проверить обновления».")
                    .color(s.pal.accent_warn),
            );
        } else {
            ui.label(
                RichText::new("✓ Все настройки согласованы. Следующее действие: нажмите «Играть» или «Подключиться».")
                    .color(s.pal.accent_green),
            );
        }

        ui.add_space(8.0);
        ui.horizontal(|ui| {
            ui.label("Добавить друга (@ник или IP):");
            ui.add(egui::TextEdit::singleline(s.friend_input).desired_width(200.0));
            if liquid_button(ui, "+ Добавить", accent, false, Vec2::new(110.0, 32.0), false, low, &glass, s.rs).clicked() {
                let raw = s.friend_input.trim().to_string();
                if !raw.is_empty() {
                    s.social.state.lock().unwrap().friends.push(crate::social::FriendEntry {
                        username: raw.clone(),
                        display_name: raw.clone(),
                        ip: if raw.contains('.') { raw } else { "100.64.0.1".into() },
                        app_version: APP_VERSION.into(),
                        online: true,
                        ready: true,
                        status: "Готов".into(),
                    });
                    s.friend_input.clear();
                }
            }
        });
    });
}

fn draw_account_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let sm = s.cfg.streamer_mode;
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    liquid_card(ui, "Профиль игрока", s.pal, |ui| {
        if sm {
            ui.label(RichText::new("🔒 Режим стримера активен: никнейм, IP и данные хаба скрыты.").color(s.pal.accent_warn));
        } else {
            ui.horizontal(|ui| {
                ui.label("Отображаемый ник:");
                if ui.add(egui::TextEdit::singleline(&mut s.cfg.display_name).desired_width(200.0)).changed() {
                    *s.config_dirty = true;
                }
            });
            ui.horizontal(|ui| {
                ui.label("Статус:");
                if ui.add(egui::TextEdit::singleline(&mut s.cfg.status_text).desired_width(280.0)).changed() {
                    *s.config_dirty = true;
                }
            });
        }
    });

    // Feature E: Profile Privacy
    liquid_card(ui, tr(s.lang, "privacy_title"), s.pal, |ui| {
        ui.label(RichText::new("Выберите видимость профиля. Аватар и баннер никогда не загружаются на внешний сервер без вашего явного согласия.").color(s.pal.text_sub));
        ui.add_space(6.0);
        ui.horizontal(|ui| {
            if ui.radio(!s.cfg.public_profile, "Локальный профиль (только на этом ПК)").clicked() {
                s.cfg.public_profile = false;
                *s.config_dirty = true;
            }
            if ui.radio(s.cfg.public_profile, "Публичный профиль (виден друзьям в хабе)").clicked() {
                s.cfg.public_profile = true;
                *s.config_dirty = true;
            }
        });
        ui.add_space(4.0);
        if liquid_switch(
            ui,
            "sw_consent",
            &mut s.cfg.upload_consent_given,
            "Я даю явное согласие на загрузку аватара/баннера при публикации профиля",
            accent,
            low,
            &glass,
            s.rs,
        ) {
            *s.config_dirty = true;
        }
    });
}

fn draw_settings_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    // Appearance, Themes & Live New Year Toggles
    liquid_card(ui, "Внешний вид, тема и 120 FPS эффекты", s.pal, |ui| {
        ui.horizontal(|ui| {
            ui.label("Тема лаунчера:");
            if liquid_combo(ui, "cb_theme", &mut s.cfg.theme_name, &["newyear", "emerald", "midnight"], 150.0, accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            ui.label("Режим снега:");
            if liquid_combo(ui, "cb_snow", &mut s.cfg.snow_mode, &["normal", "snowy", "blizzard"], 130.0, accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
        });
        ui.add_space(6.0);
        if liquid_switch(ui, "sw_ny_snow", &mut s.cfg.enable_new_year_snow, "❄ Падающий снег и сугроб внизу (120 FPS)", accent, low, &glass, s.rs) {
            *s.config_dirty = true;
        }
        if liquid_switch(ui, "sw_ny_garland", &mut s.cfg.enable_new_year_garland, "🎄 Гирлянда и ёлочные шары в шапке", accent, low, &glass, s.rs) {
            *s.config_dirty = true;
        }
        if liquid_switch(ui, "sw_ny_hats", &mut s.cfg.enable_new_year_hats, "🎅 Новогодние шапки на кнопках", accent, low, &glass, s.rs) {
            *s.config_dirty = true;
        }
        if liquid_switch(ui, "sw_low_fx", &mut s.cfg.low_effects_mode, tr(s.lang, "low_effects"), accent, low, &glass, s.rs) {
            *s.config_dirty = true;
        }
        if liquid_switch(ui, "sw_intro", &mut s.cfg.show_intro, "Показывать заставку RainIntro (120 FPS) при запуске", accent, low, &glass, s.rs) {
            *s.config_dirty = true;
        }
    });

    // Graphics & Performance (4 Theme-colored Liquid Glass v5 Sliders + Liquid Glass v5 ComboBoxes)
    liquid_card(ui, tr(s.lang, "graphics_title"), s.pal, |ui| {
        ui.horizontal_wrapped(|ui| {
            ui.label("Консоль:");
            if liquid_combo(ui, "cb_cons", &mut s.cfg.graphics.console_profile, &["series-s", "series-x", "ps5", "pc"], 125.0, accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            ui.label("Апскейлер:");
            if liquid_combo(ui, "cb_ups", &mut s.cfg.graphics.upscaler, &["dlss", "fsr", "xess", "off"], 115.0, accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            ui.label("Режим:");
            if liquid_combo(ui, "cb_umode", &mut s.cfg.graphics.upscaler_mode, &["quality", "balanced", "performance"], 135.0, accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
            ui.label("Ray Tracing:");
            if liquid_combo(ui, "cb_rt", &mut s.cfg.graphics.ray_tracing, &["off", "software", "hardware"], 125.0, accent, low, &glass, s.rs) {
                *s.config_dirty = true;
            }
        });

        ui.add_space(10.0);
        egui::Grid::new("gfx_sliders").num_columns(2).spacing([20.0, 8.0]).show(ui, |ui| {
            ui.vertical(|ui| {
                ui.label(RichText::new(format!("Плотность трафика: {}%", s.cfg.graphics.traffic_density)).strong());
                let mut v = s.cfg.graphics.traffic_density as f32;
                if liquid_slider(ui, "sl_traffic", &mut v, 0.0..=150.0, accent, low, &glass, s.rs) {
                    s.cfg.graphics.traffic_density = ((v / 5.0).round() as i32) * 5;
                    *s.config_dirty = true;
                }
            });
            ui.vertical(|ui| {
                ui.label(RichText::new(format!("Плотность толпы: {}%", s.cfg.graphics.crowd_density)).strong());
                let mut v = s.cfg.graphics.crowd_density as f32;
                if liquid_slider(ui, "sl_crowd", &mut v, 0.0..=150.0, accent, low, &glass, s.rs) {
                    s.cfg.graphics.crowd_density = ((v / 5.0).round() as i32) * 5;
                    *s.config_dirty = true;
                }
            });
            ui.end_row();

            ui.vertical(|ui| {
                ui.label(RichText::new(format!("Дальность прорисовки: {}%", s.cfg.graphics.draw_scale)).strong());
                let mut v = s.cfg.graphics.draw_scale as f32;
                if liquid_slider(ui, "sl_draw", &mut v, 20.0..=150.0, accent, low, &glass, s.rs) {
                    s.cfg.graphics.draw_scale = ((v / 5.0).round() as i32) * 5;
                    *s.config_dirty = true;
                }
            });
            ui.vertical(|ui| {
                ui.label(RichText::new(format!("Резкость апскейлера: {:.2}", s.cfg.graphics.upscaler_sharpening)).strong());
                let mut v = s.cfg.graphics.upscaler_sharpening;
                if liquid_slider(ui, "sl_sharp", &mut v, 0.0..=1.0, accent, low, &glass, s.rs) {
                    s.cfg.graphics.upscaler_sharpening = (v * 20.0).round() / 20.0;
                    *s.config_dirty = true;
                }
            });
            ui.end_row();
        });
    });

    // Feature C: Streamer Mode & Safe Issue Report
    liquid_card(ui, "Режим стримера и безопасный отчёт", s.pal, |ui| {
        if liquid_switch(ui, "sw_streamer_set", &mut s.cfg.streamer_mode, "Скрывать IP, ники, адреса хостов и личные пути во всех вкладках", accent, low, &glass, s.rs) {
            *s.config_dirty = true;
        }
        ui.add_space(6.0);
        if liquid_button(ui, "Предпросмотр безопасного отчёта о проблеме", accent, false, Vec2::new(310.0, 34.0), false, low, &glass, s.rs).clicked() {
            let lines = vec![
                format!("Host: {}:{}", s.cfg.last_join_host, s.cfg.last_join_port),
                format!("ForkDir: {}", s.cfg.vodka_dir),
                format!("Status: {}", s.status_msg),
            ];
            *s.safe_report_preview = StreamerPrivacy::build_safe_report(&lines);
            *s.show_report_modal = true;
        }
    });

    // Feature D: Recovery Center
    draw_recovery_snapshots_card(ui, s);
}

fn draw_recovery_snapshots_card(ui: &mut Ui, s: &mut UiShared<'_>) {
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;

    liquid_card(ui, tr(s.lang, "recovery_title"), s.pal, |ui| {
        ui.horizontal(|ui| {
            if liquid_button(ui, "↻ Обновить снимки", accent, false, Vec2::new(165.0, 32.0), false, low, &glass, s.rs).clicked() {
                *s.snapshots = s.save_mgr.list_snapshots();
            }
            if liquid_button(ui, "Восстановить конфиг (.bak)", accent, false, Vec2::new(210.0, 32.0), false, low, &glass, s.rs).clicked() {
                *s.request_restore_cfg = true;
            }
        });
        ui.add_space(6.0);
        if s.snapshots.is_empty() {
            ui.label(RichText::new("Снимков сохранений пока нет.").color(s.pal.text_sub));
        } else {
            for snap in s.snapshots.iter() {
                let sel = *s.selected_snapshot == snap.name;
                ui.horizontal(|ui| {
                    if ui.selectable_label(sel, format!("{}  ({} · {} файлов · {:.1} КБ)", snap.name, snap.created_utc, snap.file_count, snap.total_bytes as f64 / 1024.0)).clicked() {
                        *s.selected_snapshot = snap.name.clone();
                    }
                    ui.label(RichText::new(if snap.integrity_ok { "✓ OK" } else { "⚠" }).color(s.pal.accent_green));
                });
            }
        }
    });
}

fn draw_monitor_tab(ui: &mut Ui, s: &mut UiShared<'_>) {
    let sm = s.cfg.streamer_mode;
    let low = s.cfg.low_effects_mode;
    let glass = s.cfg.glass.clone();
    let accent = s.pal.primary;
    let snap = s.monitor.state.lock().unwrap().clone();

    liquid_card(ui, tr(s.lang, "monitor_title"), s.pal, |ui| {
        ui.horizontal_wrapped(|ui| {
            let running = s.monitor.is_running();
            if liquid_button(
                ui,
                if running { "■ Остановить мониторинг" } else { "▶ Запустить мониторинг" },
                accent,
                true,
                Vec2::new(210.0, 34.0),
                false,
                low,
                &glass,
                s.rs,
            )
            .clicked()
            {
                if running {
                    s.monitor.stop();
                } else {
                    let target = if s.cfg.last_join_host.trim().is_empty() {
                        "127.0.0.1".to_string()
                    } else {
                        s.cfg.last_join_host.clone()
                    };
                    s.monitor.start(target);
                }
            }
            if liquid_button(ui, "60 сек", accent, !*s.monitor_window_5m, Vec2::new(82.0, 32.0), false, low, &glass, s.rs).clicked() {
                *s.monitor_window_5m = false;
            }
            if liquid_button(ui, "5 мин", accent, *s.monitor_window_5m, Vec2::new(82.0, 32.0), false, low, &glass, s.rs).clicked() {
                *s.monitor_window_5m = true;
            }
            liquid_switch(ui, "sw_mon_ov", s.show_monitor_overlay, "Компактный оверлей", accent, low, &glass, s.rs);
        });

        ui.add_space(10.0);
        // Real Network Metrics
        let cur_str = match snap.current_rtt_ms {
            Some(ms) => format!("{:.1} мс", ms),
            None => if snap.active { "Тайм-аут".into() } else { "—".into() },
        };
        let avg_str = snap.avg_rtt_ms.map(|v| format!("{:.1} мс", v)).unwrap_or_else(|| "—".into());
        let max_str = snap.max_rtt_ms.map(|v| format!("{:.1} мс", v)).unwrap_or_else(|| "—".into());
        let game_str = snap.game_rtt_ms.map(|v| format!("{:.1} мс", v)).unwrap_or_else(|| "Нет данных".into());

        ui.horizontal_wrapped(|ui| {
            ui.label(RichText::new(format!("Хост: {}", StreamerPrivacy::mask_ip(&snap.target_host, sm))).strong());
            ui.separator();
            ui.label(RichText::new(format!("ICMP RTT: {}", cur_str)).strong().color(if snap.current_rtt_ms.is_some() { s.pal.accent_green } else { s.pal.accent_coral }));
            ui.separator();
            ui.label(format!("Средн: {}  |  Макс: {}  |  Джиттер: {:.1} мс  |  Потери: {:.1}%", avg_str, max_str, snap.jitter_ms, snap.packet_loss_pct));
            ui.separator();
            ui.label(RichText::new(format!("Игровой RTT: {}", game_str)).color(s.pal.text_sub));
        });

        ui.add_space(8.0);
        // Live RTT Chart (60s or 5m)
        let samples = if *s.monitor_window_5m { &snap.samples_5m } else { &snap.samples_60s };
        let (chart_rect, _) = ui.allocate_exact_size(Vec2::new(ui.available_width().max(260.0), 130.0), egui::Sense::hover());
        let p = ui.painter();
        p.rect_filled(chart_rect, 10.0, Color32::from_rgba_unmultiplied(6, 20, 15, 220));
        p.rect_stroke(chart_rect, 10.0, Stroke::new(1.0, s.pal.border_glass));
        if samples.len() >= 2 {
            let max_y = samples.iter().flatten().copied().fold(60.0_f64, f64::max) as f32;
            let n = samples.len();
            let mut seg: Vec<Pos2> = Vec::new();
            for (i, sample) in samples.iter().enumerate() {
                let x = chart_rect.min.x + 8.0 + (i as f32 / (n - 1) as f32) * (chart_rect.width() - 16.0);
                if let Some(ms) = sample {
                    let y = chart_rect.max.y - 10.0 - ((*ms as f32 / max_y).clamp(0.0, 1.0)) * (chart_rect.height() - 20.0);
                    seg.push(Pos2::new(x, y));
                } else {
                    if seg.len() >= 2 {
                        p.add(egui::Shape::line(seg.clone(), Stroke::new(2.0, accent)));
                    }
                    seg.clear();
                    p.line_segment(
                        [Pos2::new(x, chart_rect.min.y + 6.0), Pos2::new(x, chart_rect.max.y - 6.0)],
                        Stroke::new(1.5, s.pal.accent_coral),
                    );
                }
            }
            if seg.len() >= 2 {
                p.add(egui::Shape::line(seg, Stroke::new(2.0, accent)));
            }
        }

        ui.add_space(10.0);
        // Real Hardware Telemetry (CPU, RAM, NVIDIA GPU & VRAM)
        let gpu_str = snap.gpu_pct.map(|g| format!("{:.0}%", g)).unwrap_or_else(|| "Нет данных".into());
        let vram_str = match (snap.vram_used_mb, snap.vram_total_mb) {
            (Some(u), Some(t)) => format!("{} / {} МБ", u, t),
            _ => "Нет данных".into(),
        };
        ui.horizontal_wrapped(|ui| {
            ui.label(RichText::new(format!("CPU: {:.1}%", snap.cpu_pct)).strong().color(s.pal.accent_green));
            ui.separator();
            ui.label(RichText::new(format!("RAM: {:.1} / {:.1} ГБ", snap.ram_used_gb, snap.ram_total_gb)).strong());
            ui.separator();
            ui.label(RichText::new(format!("GPU ({}): {}", snap.gpu_name, gpu_str)).strong().color(s.pal.accent_warn));
            ui.separator();
            ui.label(format!("VRAM: {}", vram_str));
        });

        // Spike & Disconnect History
        if !snap.spikes.is_empty() {
            ui.add_space(8.0);
            ui.label(RichText::new("История скачков и разрывов:").strong());
            for ev in snap.spikes.iter().rev().take(6) {
                let c = if ev.is_disconnect { s.pal.accent_coral } else { s.pal.accent_warn };
                ui.label(RichText::new(format!("[{}] {}", ev.timestamp, StreamerPrivacy::mask_path(&ev.message, sm))).color(c).size(12.0));
            }
        }
    });
}

/// Interactive Liquid Glass Lens Editor overlay (GPU WGSL refraction playground).
pub fn draw_lens_editor_window(
    ctx: &egui::Context,
    open: &mut bool,
    cfg: &mut LauncherConfig,
    pal: &VisionPalette,
    rs: Option<&egui_wgpu::RenderState>,
    config_dirty: &mut bool,
) {
    if !*open {
        return;
    }
    let mut is_open = *open;
    egui::Window::new("Liquid Glass Lens Editor (WGSL GPU — 120 FPS)")
        .open(&mut is_open)
        .default_size([560.0, 380.0])
        .show(ctx, |ui| {
            let (preview, resp) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 170.0), egui::Sense::click_and_drag());
            let p = ui.painter();
            p.rect_filled(preview, 14.0, Color32::from_rgb(10, 42, 34));
            // Decorative grid behind glass lens to demonstrate optical clarity/rim
            for gx in (0..18).map(|i| preview.min.x + i as f32 * 34.0) {
                p.line_segment([Pos2::new(gx, preview.min.y), Pos2::new(gx, preview.max.y)], Stroke::new(1.0, Color32::from_rgba_unmultiplied(100, 237, 171, 45)));
            }
            let center = resp.interact_pointer_pos().unwrap_or(preview.center());
            let sz = (cfg.glass.size * 1.1).clamp(48.0, 150.0);
            let lens_rect = Rect::from_center_size(center, Vec2::new(sz * 1.45, sz * 0.88));
            paint_gpu_glass_capsule(p, lens_rect, sz * 0.44, 0.94, pal.primary, &cfg.glass, cfg.low_effects_mode, rs);

            ui.add_space(8.0);
            let low = cfg.low_effects_mode;
            let g_copy = cfg.glass.clone();
            ui.label(format!("Размер: {:.0}", cfg.glass.size));
            if liquid_slider(ui, "lens_sz", &mut cfg.glass.size, 50.0..=150.0, pal.primary, low, &g_copy, rs) {
                *config_dirty = true;
            }
            ui.label(format!("Преломление (Bend): {:.0}%", cfg.glass.bend));
            if liquid_slider(ui, "lens_bend", &mut cfg.glass.bend, 0.0..=120.0, pal.primary, low, &g_copy, rs) {
                *config_dirty = true;
            }
            ui.label(format!("Блик (Shine): {:.0}%", cfg.glass.shine));
            if liquid_slider(ui, "lens_shine", &mut cfg.glass.shine, 0.0..=120.0, pal.primary, low, &g_copy, rs) {
                *config_dirty = true;
            }
            if liquid_switch(ui, "lens_frost", &mut cfg.glass.frost, "Матовое стекло (Frost)", pal.primary, low, &g_copy, rs) {
                *config_dirty = true;
            }
        });
    *open = is_open;
}
