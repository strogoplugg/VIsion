use serde::{Deserialize, Serialize};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};

use crate::services::APP_VERSION;

#[derive(Clone, Debug, Serialize, Deserialize)]
pub struct FriendEntry {
    pub username: String,
    pub display_name: String,
    pub ip: String,
    pub app_version: String,
    pub online: bool,
    pub ready: bool,
    pub status: String,
}

#[derive(Clone, Debug, Default)]
pub struct SocialState {
    pub hub_running: bool,
    pub friends: Vec<FriendEntry>,
    pub room_host: String,
    pub room_settings_summary: String,
}

/// Embedded zero-admin HTTP/JSON P2P Social Hub (TCP 7778) in pure Rust.
pub struct EmbeddedSocialHub {
    pub state: Arc<Mutex<SocialState>>,
    stop_flag: Arc<AtomicBool>,
}

impl EmbeddedSocialHub {
    pub fn new() -> Self {
        Self {
            state: Arc::new(Mutex::new(SocialState::default())),
            stop_flag: Arc::new(AtomicBool::new(false)),
        }
    }

    pub fn start(&self, username: String, display_name: String) {
        let state = Arc::clone(&self.state);
        let stop = Arc::clone(&self.stop_flag);
        std::thread::spawn(move || {
            let Ok(server) = tiny_http::Server::http("0.0.0.0:7778") else {
                return;
            };
            state.lock().unwrap().hub_running = true;
            while !stop.load(Ordering::SeqCst) {
                match server.recv_timeout(std::time::Duration::from_millis(250)) {
                    Ok(Some(req)) => {
                        let body = serde_json::json!({
                            "ok": true,
                            "appVersion": APP_VERSION,
                            "username": username,
                            "displayName": display_name,
                            "service": "VISION-Social-Hub-Rust"
                        })
                        .to_string();
                        let resp = tiny_http::Response::from_string(body).with_header(
                            tiny_http::Header::from_bytes(
                                &b"Content-Type"[..],
                                &b"application/json; charset=utf-8"[..],
                            )
                            .unwrap(),
                        );
                        let _ = req.respond(resp);
                    }
                    _ => {}
                }
            }
            state.lock().unwrap().hub_running = false;
        });
    }

    pub fn stop(&self) {
        self.stop_flag.store(true, Ordering::SeqCst);
    }
}
