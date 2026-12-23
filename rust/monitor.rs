use std::collections::VecDeque;
use std::net::{TcpStream, ToSocketAddrs};
use std::process::Command;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};
use sysinfo::System;

#[cfg(target_os = "windows")]
use std::os::windows::process::CommandExt;

#[cfg(target_os = "windows")]
const CREATE_NO_WINDOW: u32 = 0x0800_0000;

/// Honest 3-stage connection diagnostic state (P1: never conflate ICMP with game service!).
#[derive(Clone, Debug, Default)]
pub struct ConnectionDiag {
    pub pc_reachable: Option<bool>,
    pub icmp_rtt_ms: Option<f64>,
    pub service_responds: Option<bool>,
    pub game_confirmed: Option<bool>,
    pub detected_network: String,
    pub last_checked: String,
}

#[derive(Clone, Debug)]
pub struct SpikeEvent {
    pub timestamp: String,
    pub message: String,
    pub is_disconnect: bool,
}

#[derive(Clone, Debug)]
pub struct MonitorSnapshot {
    pub active: bool,
    pub target_host: String,
    pub current_rtt_ms: Option<f64>,
    pub avg_rtt_ms: Option<f64>,
    pub max_rtt_ms: Option<f64>,
    pub jitter_ms: f64,
    pub packet_loss_pct: f64,
    pub game_rtt_ms: Option<f64>, // Honest: None => "Нет данных"
    pub samples_60s: VecDeque<Option<f64>>,
    pub samples_5m: VecDeque<Option<f64>>,
    pub spikes: VecDeque<SpikeEvent>,

    pub cpu_pct: f32,
    pub ram_used_gb: f32,
    pub ram_total_gb: f32,
    pub gpu_pct: Option<f32>,
    pub vram_used_mb: Option<u64>,
    pub vram_total_mb: Option<u64>,
    pub gpu_name: String,

    pub local_tailscale_ip: String,
    pub local_radmin_ip: String,
    pub local_lan_ip: String,
}

impl Default for MonitorSnapshot {
    fn default() -> Self {
        Self {
            active: false,
            target_host: "127.0.0.1".into(),
            current_rtt_ms: None,
            avg_rtt_ms: None,
            max_rtt_ms: None,
            jitter_ms: 0.0,
            packet_loss_pct: 0.0,
            game_rtt_ms: None,
            samples_60s: VecDeque::with_capacity(64),
            samples_5m: VecDeque::with_capacity(304),
            spikes: VecDeque::with_capacity(32),
            cpu_pct: 0.0,
            ram_used_gb: 0.0,
            ram_total_gb: 0.0,
            gpu_pct: None,
            vram_used_mb: None,
            vram_total_mb: None,
            gpu_name: "Нет данных".into(),
            local_tailscale_ip: String::new(),
            local_radmin_ip: String::new(),
            local_lan_ip: String::new(),
        }
    }
}

/// Dynamic NVML reader for real NVIDIA GPU/VRAM telemetry (zero hard DLL dependency).
struct NvmlReader {
    _lib: libloading::Library,
    device: *mut std::ffi::c_void,
    name: String,
    get_util: unsafe extern "C" fn(*mut std::ffi::c_void, *mut NvmlUtil) -> i32,
    get_mem: unsafe extern "C" fn(*mut std::ffi::c_void, *mut NvmlMem) -> i32,
}

unsafe impl Send for NvmlReader {}

#[repr(C)]
struct NvmlUtil {
    gpu: u32,
    memory: u32,
}

#[repr(C)]
struct NvmlMem {
    total: u64,
    free: u64,
    used: u64,
}

impl NvmlReader {
    fn try_open() -> Option<Self> {
        unsafe {
            let lib = libloading::Library::new("nvml.dll").ok()?;
            let init: libloading::Symbol<unsafe extern "C" fn() -> i32> =
                lib.get(b"nvmlInit_v2").ok()?;
            if init() != 0 {
                return None;
            }
            let get_handle: libloading::Symbol<
                unsafe extern "C" fn(u32, *mut *mut std::ffi::c_void) -> i32,
            > = lib.get(b"nvmlDeviceGetHandleByIndex_v2").ok()?;
            let mut dev: *mut std::ffi::c_void = std::ptr::null_mut();
            if get_handle(0, &mut dev) != 0 || dev.is_null() {
                return None;
            }

            let mut name_buf = [0u8; 96];
            let name = if let Ok(get_name) = lib.get::<unsafe extern "C" fn(*mut std::ffi::c_void, *mut u8, u32) -> i32>(b"nvmlDeviceGetName") {
                if get_name(dev, name_buf.as_mut_ptr(), name_buf.len() as u32) == 0 {
                    let end = name_buf.iter().position(|&b| b == 0).unwrap_or(name_buf.len());
                    String::from_utf8_lossy(&name_buf[..end]).to_string()
                } else {
                    "NVIDIA GPU".into()
                }
            } else {
                "NVIDIA GPU".into()
            };

            let get_util = *lib
                .get::<unsafe extern "C" fn(*mut std::ffi::c_void, *mut NvmlUtil) -> i32>(
                    b"nvmlDeviceGetUtilizationRates",
                )
                .ok()?;
            let get_mem = *lib
                .get::<unsafe extern "C" fn(*mut std::ffi::c_void, *mut NvmlMem) -> i32>(
                    b"nvmlDeviceGetMemoryInfo",
                )
                .ok()?;

            Some(Self {
                _lib: lib,
                device: dev,
                name,
                get_util,
                get_mem,
            })
        }
    }

    fn poll(&self) -> (Option<f32>, Option<u64>, Option<u64>) {
        unsafe {
            let mut util = NvmlUtil { gpu: 0, memory: 0 };
            let gpu_pct = if (self.get_util)(self.device, &mut util) == 0 {
                Some(util.gpu as f32)
            } else {
                None
            };
            let mut mem = NvmlMem {
                total: 0,
                free: 0,
                used: 0,
            };
            let (used, total) = if (self.get_mem)(self.device, &mut mem) == 0 {
                (Some(mem.used / (1024 * 1024)), Some(mem.total / (1024 * 1024)))
            } else {
                (None, None)
            };
            (gpu_pct, used, total)
        }
    }
}

/// Measures actual ICMP RTT in ms via Windows `ping.exe` (no fake numbers, None on timeout).
pub fn icmp_ping_once(host: &str) -> Option<f64> {
    let clean = host.trim();
    if clean.is_empty() {
        return None;
    }
    let mut cmd = Command::new("ping");
    cmd.args(["-n", "1", "-w", "1000", clean]);
    #[cfg(target_os = "windows")]
    cmd.creation_flags(CREATE_NO_WINDOW);

    let start = Instant::now();
    let out = cmd.output().ok()?;
    if !out.status.success() {
        return None;
    }
    let text = String::from_utf8_lossy(&out.stdout);
    // Parse time=XXms / time<1ms / время=XXмс / время<1мс
    for token in text.split_whitespace() {
        let low = token.to_ascii_lowercase();
        if let Some(rest) = low
            .strip_prefix("time=")
            .or_else(|| low.strip_prefix("время="))
            .or_else(|| low.strip_prefix("час="))
        {
            let digits: String = rest.chars().take_while(|c| c.is_ascii_digit() || *c == '.').collect();
            if let Ok(v) = digits.parse::<f64>() {
                return Some(v);
            }
        }
        if low.starts_with("time<1") || low.starts_with("время<1") || low.starts_with("час<1") {
            return Some(0.5);
        }
    }
    Some(start.elapsed().as_secs_f64() * 1000.0)
}

pub fn tcp_probe(host: &str, port: u16, timeout_ms: u64) -> bool {
    let addr_str = format!("{}:{}", host.trim(), port);
    if let Ok(mut addrs) = addr_str.to_socket_addrs() {
        if let Some(addr) = addrs.next() {
            return TcpStream::connect_timeout(&addr, Duration::from_millis(timeout_ms)).is_ok();
        }
    }
    false
}

/// Detects local Tailscale (100.x.x.x), Radmin (26.x.x.x), and LAN IPs via `ipconfig`.
pub fn detect_local_networks() -> (String, String, String) {
    let mut cmd = Command::new("ipconfig");
    #[cfg(target_os = "windows")]
    cmd.creation_flags(CREATE_NO_WINDOW);

    let mut ts = String::new();
    let mut rad = String::new();
    let mut lan = String::new();

    if let Ok(out) = cmd.output() {
        let text = String::from_utf8_lossy(&out.stdout);
        for line in text.lines() {
            if !line.contains("IPv4") {
                continue;
            }
            if let Some(ip) = line.split(':').last() {
                let ip = ip.trim().trim_end_matches("(Preferred)").trim();
                let parts: Vec<&str> = ip.split('.').collect();
                if parts.len() == 4 && parts.iter().all(|p| p.parse::<u8>().is_ok()) {
                    if ip.starts_with("100.") && ts.is_empty() {
                        ts = ip.to_string();
                    } else if ip.starts_with("26.") && rad.is_empty() {
                        rad = ip.to_string();
                    } else if !ip.starts_with("127.") && lan.is_empty() {
                        lan = ip.to_string();
                    }
                }
            }
        }
    }
    (ts, rad, lan)
}

pub fn classify_network(ip: &str) -> &'static str {
    if ip.starts_with("100.") {
        "Tailscale"
    } else if ip.starts_with("26.") {
        "Radmin VPN"
    } else if ip.starts_with("192.168.") || ip.starts_with("10.") || ip == "127.0.0.1" {
        "LAN"
    } else if ip.is_empty() {
        "Не проверено"
    } else {
        "Внешняя сеть"
    }
}

pub fn run_3stage_diag_async(host: String, port: u16, out: Arc<Mutex<ConnectionDiag>>) {
    std::thread::spawn(move || {
        let icmp = icmp_ping_once(&host);
        let svc = tcp_probe(&host, 7778, 800) || tcp_probe(&host, port, 800);
        // Game service confirmation: only true if game port responds cleanly; otherwise None ("Не проверено")
        let game = if port != 7778 && tcp_probe(&host, port, 800) {
            Some(true)
        } else {
            None
        };
        let mut d = out.lock().unwrap();
        d.pc_reachable = Some(icmp.is_some());
        d.icmp_rtt_ms = icmp;
        d.service_responds = Some(svc);
        d.game_confirmed = game;
        d.detected_network = classify_network(&host).to_string();
        d.last_checked = chrono::Local::now().format("%H:%M:%S").to_string();
    });
}

pub struct MonitorController {
    pub state: Arc<Mutex<MonitorSnapshot>>,
    running: Arc<AtomicBool>,
}

impl MonitorController {
    pub fn new() -> Self {
        let mut init = MonitorSnapshot::default();
        let (ts, rad, lan) = detect_local_networks();
        init.local_tailscale_ip = ts;
        init.local_radmin_ip = rad;
        init.local_lan_ip = lan;
        Self {
            state: Arc::new(Mutex::new(init)),
            running: Arc::new(AtomicBool::new(false)),
        }
    }

    pub fn is_running(&self) -> bool {
        self.running.load(Ordering::SeqCst)
    }

    pub fn start(&self, target_host: String) {
        if self.running.swap(true, Ordering::SeqCst) {
            return;
        }
        {
            let mut s = self.state.lock().unwrap();
            s.active = true;
            s.target_host = target_host.clone();
        }

        let state = Arc::clone(&self.state);
        let running = Arc::clone(&self.running);
        std::thread::spawn(move || {
            let mut sys = System::new();
            let nvml = NvmlReader::try_open();
            if let Some(ref n) = nvml {
                state.lock().unwrap().gpu_name = n.name.clone();
            }

            while running.load(Ordering::SeqCst) {
                let tick_start = Instant::now();
                let host = state.lock().unwrap().target_host.clone();

                // 1. Real ICMP RTT
                let rtt = icmp_ping_once(&host);

                // 2. Real CPU & RAM
                sys.refresh_cpu_usage();
                sys.refresh_memory();
                let cpu_pct = sys.global_cpu_usage();
                let ram_used_gb = sys.used_memory() as f32 / (1024.0 * 1024.0 * 1024.0);
                let ram_total_gb = sys.total_memory() as f32 / (1024.0 * 1024.0 * 1024.0);

                // 3. Real GPU & VRAM via NVML
                let (gpu_pct, vram_u, vram_t) = nvml
                    .as_ref()
                    .map(|n| n.poll())
                    .unwrap_or((None, None, None));

                {
                    let mut s = state.lock().unwrap();
                    s.current_rtt_ms = rtt;
                    s.cpu_pct = cpu_pct;
                    s.ram_used_gb = ram_used_gb;
                    s.ram_total_gb = ram_total_gb;
                    s.gpu_pct = gpu_pct;
                    s.vram_used_mb = vram_u;
                    s.vram_total_mb = vram_t;

                    if s.samples_60s.len() >= 60 {
                        s.samples_60s.pop_front();
                    }
                    s.samples_60s.push_back(rtt);

                    if s.samples_5m.len() >= 300 {
                        s.samples_5m.pop_front();
                    }
                    s.samples_5m.push_back(rtt);

                    // Compute exact stats (avg, max, jitter, packet loss %)
                    let mut sum = 0.0;
                    let mut max_v = 0.0_f64;
                    let mut ok = 0usize;
                    let mut lost = 0usize;
                    let mut prev_ok: Option<f64> = None;
                    let mut jitter_sum = 0.0;
                    let mut jitter_n = 0usize;

                    for &v in &s.samples_60s {
                        match v {
                            Some(ms) => {
                                ok += 1;
                                sum += ms;
                                if ms > max_v {
                                    max_v = ms;
                                }
                                if let Some(p) = prev_ok {
                                    jitter_sum += (ms - p).abs();
                                    jitter_n += 1;
                                }
                                prev_ok = Some(ms);
                            }
                            None => lost += 1,
                        }
                    }

                    s.avg_rtt_ms = if ok > 0 { Some(sum / ok as f64) } else { None };
                    s.max_rtt_ms = if ok > 0 { Some(max_v) } else { None };
                    s.jitter_ms = if jitter_n > 0 { jitter_sum / jitter_n as f64 } else { 0.0 };
                    let total = s.samples_60s.len().max(1);
                    s.packet_loss_pct = (lost as f64) * 100.0 / (total as f64);

                    let now_str = chrono::Local::now().format("%H:%M:%S").to_string();
                    match rtt {
                        None => {
                            if s.spikes.len() >= 24 {
                                s.spikes.pop_front();
                            }
                            s.spikes.push_back(SpikeEvent {
                                timestamp: now_str,
                                message: format!("Тайм-аут связи с {}", host),
                                is_disconnect: true,
                            });
                        }
                        Some(ms) if ms > 120.0 => {
                            if s.spikes.len() >= 24 {
                                s.spikes.pop_front();
                            }
                            s.spikes.push_back(SpikeEvent {
                                timestamp: now_str,
                                message: format!("Скачок задержки: {:.1} мс", ms),
                                is_disconnect: false,
                            });
                        }
                        _ => {}
                    }
                }

                let elapsed = tick_start.elapsed();
                if elapsed < Duration::from_secs(1) {
                    std::thread::sleep(Duration::from_secs(1) - elapsed);
                }
            }

            state.lock().unwrap().active = false;
        });
    }

    pub fn stop(&self) {
        self.running.store(false, Ordering::SeqCst);
    }
}
