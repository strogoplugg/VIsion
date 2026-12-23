#![allow(clippy::missing_safety_doc)]

use std::slice;

#[link(name = "winmm")]
extern "system" {
    fn timeBeginPeriod(uPeriod: u32) -> u32;
    fn timeEndPeriod(uPeriod: u32) -> u32;
}

/// Returns packed version (major << 16 | minor << 8 | patch) = 3.7.0
#[no_mangle]
pub extern "C" fn vision_core_version() -> u32 {
    (3 << 16) | (7 << 8) | 0
}

/// Enables (1) or disables (0) 1ms Windows multimedia timer resolution for 120 FPS pacing.
#[no_mangle]
pub extern "C" fn vision_timer_boost(enable: i32) -> i32 {
    unsafe {
        if enable != 0 {
            if timeBeginPeriod(1) == 0 { 1 } else { 0 }
        } else {
            if timeEndPeriod(1) == 0 { 1 } else { 0 }
        }
    }
}

#[inline(always)]
fn smoothstep(x: f64) -> f64 {
    let c = x.clamp(0.0, 1.0);
    c * c * (3.0 - 2.0 * c)
}

#[repr(C)]
#[derive(Copy, Clone)]
pub struct RainStreakOut {
    pub x1: f64,
    pub y1: f64,
    pub x2: f64,
    pub y2: f64,
    pub pen_idx: i32,
    pub _pad: i32,
}

#[repr(C)]
#[derive(Copy, Clone)]
pub struct RainBeadOut {
    pub x: f64,
    pub y: f64,
    pub r: f64,
    pub stretch: f64,
}

#[repr(C)]
#[derive(Copy, Clone)]
pub struct RainFrameOut {
    pub rain_opacity: f64,
    pub window_opacity: f64,
    pub scale: f64,
    pub u: f64,
    pub drop_active: i32,
    pub splash_active: i32,
    pub drop_x: f64,
    pub drop_y: f64,
    pub drop_r: f64,
    pub drop_stretch: f64,
    pub ripple_radius: f64,
    pub splash_fade: f64,
    pub center_bead_opacity: f64,
    pub center_bead_r: f64,
    pub logo_reveal_r: f64,
    pub logo_ring_alpha: f64,
}

/// Computes an entire RainIntro splash frame at 120 FPS in native Rust (zero allocations).
/// `rain_seeds` is a flat array of `count * 4` doubles: [y0, x0, speed_seed, len_seed].
#[no_mangle]
pub unsafe extern "C" fn vision_rain_compute(
    w: f64,
    h: f64,
    t: f64,
    rain_seeds: *const f64,
    streak_count: i32,
    streaks_out: *mut RainStreakOut,
    beads_out: *mut RainBeadOut,
    bead_count: i32,
    frame_out: *mut RainFrameOut,
) {
    if rain_seeds.is_null() || streaks_out.is_null() || beads_out.is_null() || frame_out.is_null() {
        return;
    }
    let sc = streak_count.max(0) as usize;
    let bc = bead_count.max(0) as usize;
    let seeds = slice::from_raw_parts(rain_seeds, sc * 4);
    let streaks = slice::from_raw_parts_mut(streaks_out, sc);
    let beads = slice::from_raw_parts_mut(beads_out, bc);

    let span_h = h + 110.0;
    let span_w = w + 180.0;
    for k in 0..sc {
        let base = k * 4;
        let s0 = seeds[base];
        let s1 = seeds[base + 1];
        let s2 = seeds[base + 2];
        let s3 = seeds[base + 3];
        let speed = 500.0 + s2 * 950.0;
        let y = (s0 * span_h + speed * t).rem_euclid(span_h) - 55.0;
        let x = s1 * span_w - y * 0.14;
        let len = 8.0 + speed * 0.029 * s3;
        let pen_idx = ((s2 * 4.0) as i32).clamp(0, 3);
        streaks[k] = RainStreakOut {
            x1: x + len * 0.14,
            y1: y - len,
            x2: x,
            y2: y,
            pen_idx,
            _pad: 0,
        };
    }

    let u = t - 1.0;
    let mut f = RainFrameOut {
        rain_opacity: 1.0 - smoothstep((t - 0.91) / 0.42),
        window_opacity: 1.0 - smoothstep((t - 1.68) / 0.22),
        scale: (w / 900.0).min(h / 620.0),
        u,
        drop_active: 0,
        splash_active: 0,
        drop_x: 0.0,
        drop_y: 0.0,
        drop_r: 0.0,
        drop_stretch: 1.0,
        ripple_radius: 0.0,
        splash_fade: 0.0,
        center_bead_opacity: 0.0,
        center_bead_r: 0.0,
        logo_reveal_r: 0.0,
        logo_ring_alpha: 0.0,
    };

    if u < 0.0 {
        let q = (1.0 + u / 0.37).max(0.0);
        if q > 0.0 {
            f.drop_active = 1;
            f.drop_x = 52.0 * (1.0 - q);
            f.drop_y = -390.0 * (1.0 - q * q);
            f.drop_r = 3.0 + 32.0 * q * q * q;
            f.drop_stretch = 1.54 - 0.38 * q;
        }
    } else {
        f.splash_active = 1;
        f.ripple_radius = 34.0 + 205.0 * (1.0 - (-5.0 * u).exp());
        f.splash_fade = 1.0 - smoothstep(u / 0.62);
        f.center_bead_opacity = 1.0 - smoothstep(u / 0.33);
        f.center_bead_r = 34.0 + 80.0 * smoothstep(u / 0.28);
        f.logo_reveal_r = 2.0 + 143.0 * smoothstep(u / 0.48);
        f.logo_ring_alpha = 1.0 - smoothstep(u / 0.49);

        let u2 = 220.0 * u * u;
        let max_b = bc.min(sc);
        for j in 0..max_b {
            let base = j * 4;
            let a = (j as f64) * 2.4;
            let dist = 30.0 + (150.0 + seeds[base + 2] * 330.0) * u;
            beads[j] = RainBeadOut {
                x: a.cos() * dist,
                y: a.sin() * dist + u2,
                r: 1.0 + seeds[base] * 4.0,
                stretch: 1.1,
            };
        }
    }

    *frame_out = f;
}

#[repr(C)]
#[derive(Copy, Clone)]
pub struct SnowFlakeState {
    pub x: f64,
    pub y: f64,
    pub radius: f64,
    pub speed_y: f64,
    pub sway_amp: f64,
    pub sway_freq: f64,
    pub phase: f64,
    pub drift_x: f64,
}

/// Steps all snowflakes in native Rust and accumulates snowdrift bins.
/// Returns 1 if any drift bin increased, 0 otherwise.
#[no_mangle]
pub unsafe extern "C" fn vision_snow_step(
    flakes_ptr: *mut SnowFlakeState,
    flake_count: i32,
    bins_ptr: *mut f64,
    bin_count: i32,
    w: f64,
    h: f64,
    dt_sec: f64,
    time_sec: f64,
    max_drift_h: f64,
    accum_step: f64,
    rng_seed: *mut u64,
) -> i32 {
    if flakes_ptr.is_null() || flake_count <= 0 || w <= 10.0 || h <= 10.0 {
        return 0;
    }
    let flakes = slice::from_raw_parts_mut(flakes_ptr, flake_count as usize);
    let has_bins = !bins_ptr.is_null() && bin_count > 1;
    let bins = if has_bins {
        slice::from_raw_parts_mut(bins_ptr, bin_count as usize)
    } else {
        &mut []
    };

    let mut state = if rng_seed.is_null() {
        0x9E37_79B9_7F4A_7C15u64
    } else {
        *rng_seed
    };
    let mut next_f64 = || -> f64 {
        // xorshift64*
        state ^= state >> 12;
        state ^= state << 25;
        state ^= state >> 27;
        let v = state.wrapping_mul(0x2545_F491_4F6C_DD1Du64);
        ((v >> 11) as f64) * (1.0 / ((1u64 << 53) as f64))
    };

    let mut drift_changed = 0i32;
    let dt = dt_sec.clamp(0.0005, 0.05);
    let bcount_f = (bin_count - 1).max(1) as f64;

    for fl in flakes.iter_mut() {
        fl.y += fl.speed_y * dt;
        let sway = (time_sec * fl.sway_freq + fl.phase).sin() * fl.sway_amp * dt;
        fl.x += sway + fl.drift_x * dt;

        if fl.x < -12.0 {
            fl.x = w + 8.0;
        } else if fl.x > w + 12.0 {
            fl.x = -8.0;
        }

        if fl.y > h + 6.0 {
            if has_bins {
                let idx = (((fl.x / w).clamp(0.0, 1.0)) * bcount_f) as usize;
                let idx = idx.min(bins.len() - 1);
                if bins[idx] < max_drift_h {
                    bins[idx] = (bins[idx] + accum_step).min(max_drift_h);
                    if idx > 0 {
                        bins[idx - 1] = (bins[idx - 1] + accum_step * 0.45).min(max_drift_h);
                    }
                    if idx + 1 < bins.len() {
                        bins[idx + 1] = (bins[idx + 1] + accum_step * 0.45).min(max_drift_h);
                    }
                    drift_changed = 1;
                }
            }
            fl.y = -8.0 - next_f64() * 24.0;
            fl.x = next_f64() * w;
        }
    }

    if !rng_seed.is_null() {
        *rng_seed = state;
    }
    drift_changed
}

#[repr(C)]
#[derive(Copy, Clone)]
pub struct SliderPhysicsState {
    pub thumb_norm: f64,
    pub target_norm: f64,
    pub clarity: f64,
    pub target_clarity: f64,
    pub held_scale: f64,
    pub target_held: f64,
    pub vel_x: f64,
    pub deform_x: f64,
    pub deform_y: f64,
}

/// Solves Liquid Glass v5 slider/switch spring-damper physics at 120 FPS (frame-rate independent).
/// Returns 1 if still animating, 0 if settled.
#[no_mangle]
pub unsafe extern "C" fn vision_slider_step(
    state: *mut SliderPhysicsState,
    dt_sec: f64,
    glide_rate: f64,
    clarity_rate: f64,
    scale_rate: f64,
) -> i32 {
    if state.is_null() {
        return 0;
    }
    let s = &mut *state;
    let dt = dt_sec.clamp(0.0005, 0.05);

    let prev_norm = s.thumb_norm;
    let k_glide = 1.0 - (-glide_rate * dt).exp();
    s.thumb_norm += (s.target_norm - s.thumb_norm) * k_glide;

    let k_clar = 1.0 - (-clarity_rate * dt).exp();
    s.clarity += (s.target_clarity - s.clarity) * k_clar;

    let k_scale = 1.0 - (-scale_rate * dt).exp();
    s.held_scale += (s.target_held - s.held_scale) * k_scale;

    let inst_vel = (s.thumb_norm - prev_norm) / dt;
    let k_vel = 1.0 - (-22.0 * dt).exp();
    s.vel_x += (inst_vel - s.vel_x) * k_vel;

    let speed = s.vel_x.abs().min(8.0);
    let target_dx = 1.0 + (speed * 0.022).min(0.14);
    let target_dy = 1.0 / target_dx.sqrt();
    let k_def = 1.0 - (-18.0 * dt).exp();
    s.deform_x += (target_dx - s.deform_x) * k_def;
    s.deform_y += (target_dy - s.deform_y) * k_def;

    let active = (s.target_norm - s.thumb_norm).abs() > 0.0002
        || (s.target_clarity - s.clarity).abs() > 0.001
        || (s.target_held - s.held_scale).abs() > 0.001
        || (s.deform_x - 1.0).abs() > 0.001
        || s.vel_x.abs() > 0.01;

    if !active {
        s.thumb_norm = s.target_norm;
        s.clarity = s.target_clarity;
        s.held_scale = s.target_held;
        s.vel_x = 0.0;
        s.deform_x = 1.0;
        s.deform_y = 1.0;
        0
    } else {
        1
    }
}

/// Computes network telemetry aggregates (avg, max, jitter, packet loss %) in native Rust.
/// Negative sample values indicate a timeout / lost packet.
#[no_mangle]
pub unsafe extern "C" fn vision_net_stats(
    samples_ptr: *const f64,
    count: i32,
    out_avg: *mut f64,
    out_max: *mut f64,
    out_jitter: *mut f64,
    out_loss_pct: *mut f64,
) {
    if samples_ptr.is_null() || count <= 0 {
        if !out_avg.is_null() { *out_avg = -1.0; }
        if !out_max.is_null() { *out_max = -1.0; }
        if !out_jitter.is_null() { *out_jitter = 0.0; }
        if !out_loss_pct.is_null() { *out_loss_pct = 0.0; }
        return;
    }
    let samples = slice::from_raw_parts(samples_ptr, count as usize);
    let mut sum = 0.0;
    let mut max_v = 0.0;
    let mut ok = 0usize;
    let mut lost = 0usize;
    let mut prev_ok = -1.0;
    let mut jitter_sum = 0.0;
    let mut jitter_n = 0usize;

    for &v in samples {
        if v < 0.0 {
            lost += 1;
        } else {
            ok += 1;
            sum += v;
            if v > max_v {
                max_v = v;
            }
            if prev_ok >= 0.0 {
                jitter_sum += (v - prev_ok).abs();
                jitter_n += 1;
            }
            prev_ok = v;
        }
    }

    if !out_avg.is_null() {
        *out_avg = if ok > 0 { sum / (ok as f64) } else { -1.0 };
    }
    if !out_max.is_null() {
        *out_max = if ok > 0 { max_v } else { -1.0 };
    }
    if !out_jitter.is_null() {
        *out_jitter = if jitter_n > 0 { jitter_sum / (jitter_n as f64) } else { 0.0 };
    }
    if !out_loss_pct.is_null() {
        *out_loss_pct = (lost as f64) * 100.0 / (samples.len() as f64);
    }
}

/// FIPS 180-4 SHA-256 in pure native Rust (zero dependencies, release-optimized).
const K: [u32; 64] = [
    0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
    0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
    0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
    0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
    0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
    0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
    0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
    0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
];

#[inline(always)]
fn sha256_compress(state: &mut [u32; 8], block: &[u8; 64]) {
    let mut w = [0u32; 64];
    for i in 0..16 {
        w[i] = u32::from_be_bytes([
            block[i * 4],
            block[i * 4 + 1],
            block[i * 4 + 2],
            block[i * 4 + 3],
        ]);
    }
    for i in 16..64 {
        let s0 = w[i - 15].rotate_right(7) ^ w[i - 15].rotate_right(18) ^ (w[i - 15] >> 3);
        let s1 = w[i - 2].rotate_right(17) ^ w[i - 2].rotate_right(19) ^ (w[i - 2] >> 10);
        w[i] = w[i - 16]
            .wrapping_add(s0)
            .wrapping_add(w[i - 7])
            .wrapping_add(s1);
    }

    let [mut a, mut b, mut c, mut d, mut e, mut f, mut g, mut h] = *state;
    for i in 0..64 {
        let s1 = e.rotate_right(6) ^ e.rotate_right(11) ^ e.rotate_right(25);
        let ch = (e & f) ^ ((!e) & g);
        let temp1 = h
            .wrapping_add(s1)
            .wrapping_add(ch)
            .wrapping_add(K[i])
            .wrapping_add(w[i]);
        let s0 = a.rotate_right(2) ^ a.rotate_right(13) ^ a.rotate_right(22);
        let maj = (a & b) ^ (a & c) ^ (b & c);
        let temp2 = s0.wrapping_add(maj);

        h = g;
        g = f;
        f = e;
        e = d.wrapping_add(temp1);
        d = c;
        c = b;
        b = a;
        a = temp1.wrapping_add(temp2);
    }

    state[0] = state[0].wrapping_add(a);
    state[1] = state[1].wrapping_add(b);
    state[2] = state[2].wrapping_add(c);
    state[3] = state[3].wrapping_add(d);
    state[4] = state[4].wrapping_add(e);
    state[5] = state[5].wrapping_add(f);
    state[6] = state[6].wrapping_add(g);
    state[7] = state[7].wrapping_add(h);
}

#[no_mangle]
pub unsafe extern "C" fn vision_sha256_buffer(
    data_ptr: *const u8,
    len: usize,
    out_32: *mut u8,
) {
    if out_32.is_null() {
        return;
    }
    let data = if data_ptr.is_null() || len == 0 {
        &[]
    } else {
        slice::from_raw_parts(data_ptr, len)
    };

    let mut state: [u32; 8] = [
        0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a,
        0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19,
    ];

    let mut offset = 0usize;
    while offset + 64 <= data.len() {
        let mut block = [0u8; 64];
        block.copy_from_slice(&data[offset..offset + 64]);
        sha256_compress(&mut state, &block);
        offset += 64;
    }

    let rem = data.len() - offset;
    let mut pad = [0u8; 128];
    pad[..rem].copy_from_slice(&data[offset..]);
    pad[rem] = 0x80;
    let total_bits = (data.len() as u64) * 8;
    let total_len = if rem < 56 { 64 } else { 128 };
    pad[total_len - 8..total_len].copy_from_slice(&total_bits.to_be_bytes());

    let mut b1 = [0u8; 64];
    b1.copy_from_slice(&pad[0..64]);
    sha256_compress(&mut state, &b1);
    if total_len == 128 {
        let mut b2 = [0u8; 64];
        b2.copy_from_slice(&pad[64..128]);
        sha256_compress(&mut state, &b2);
    }

    let out = slice::from_raw_parts_mut(out_32, 32);
    for i in 0..8 {
        out[i * 4..i * 4 + 4].copy_from_slice(&state[i].to_be_bytes());
    }
}
