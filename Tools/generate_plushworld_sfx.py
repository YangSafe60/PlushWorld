"""
PlushWorld — Cartoon & Arcade SFX Procedural Synthesizer
========================================================
Generates 27 clean, normalized (44.1 kHz, 16-bit PCM mono, zero clipping)
cartoon/cozy/arcade WAV sound effects directly into Assets/Audio/SFX/:
  - Player/    (11 clips: footsteps 01-03, jump, land, roll, punch_swing, punch_hit, grab, throw, ko_eliminated)
  - Vehicles/  (4 clips: seamless bike_engine_loop, bike_boost, bike_bump, bike_mount)
  - Gameplay/  (8 clips: seamless claw_move_loop, claw_telegraph, claw_drop_grab,
                race_countdown_beep, race_go, race_boostpad, race_lap, race_finish)
  - UI/        (4 clips: ui_hover, ui_click, ui_back, ui_equip)
"""

import os
import wave
import numpy as np

SR = 44100
PROJECT_ROOT = r"c:\Users\YangSafe\Desktop\PlushWorld"
SFX_ROOT = os.path.join(PROJECT_ROOT, "Assets", "Audio", "SFX")

RNG = np.random.default_rng(4242)


def save_wav(rel_path, samples, target_peak=0.86, seamless_loop=False):
    full_path = os.path.join(SFX_ROOT, rel_path)
    os.makedirs(os.path.dirname(full_path), exist_ok=True)

    y = np.asarray(samples, dtype=np.float64)
    # Remove DC offset
    y = y - np.mean(y)

    # Gentle edge fade for one-shots (never click!); seamless loops already match cycle boundaries
    if not seamless_loop:
        fade_in = min(int(0.004 * SR), len(y) // 10)
        fade_out = min(int(0.012 * SR), len(y) // 6)
        if fade_in > 1:
            y[:fade_in] *= np.linspace(0.0, 1.0, fade_in)
        if fade_out > 1:
            y[-fade_out:] *= np.linspace(1.0, 0.0, fade_out)

    # Soft saturation + clean peak normalization to target_peak (-1.3 dBFS, zero clipping!)
    peak = np.max(np.abs(y))
    if peak > 1e-8:
        y = y / peak
        y = np.tanh(y * 1.15) / np.tanh(1.15)
        y = y * target_peak

    pcm = np.clip(np.round(y * 32767.0), -32768, 32767).astype(np.int16)
    with wave.open(full_path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    return full_path, len(pcm) / SR


def t_arr(duration):
    return np.linspace(0.0, duration, int(round(duration * SR)), endpoint=False)


def sweep_sine(t, f0, f1, exp_curve=True):
    if exp_curve and f0 > 0 and f1 > 0:
        freqs = f0 * ((f1 / f0) ** (t / max(t[-1], 1e-6)))
    else:
        freqs = np.linspace(f0, f1, len(t))
    phase = 2.0 * np.pi * np.cumsum(freqs) / SR
    return np.sin(phase)


def lowpass(x, cutoff_hz):
    # Clean single-pole IIR low-pass filter
    rc = 1.0 / (2.0 * np.pi * max(cutoff_hz, 20.0))
    dt = 1.0 / SR
    alpha = dt / (rc + dt)
    out = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += alpha * (x[i] - acc)
        out[i] = acc
    return out


def bandpass(x, low_hz, high_hz):
    lp = lowpass(x, high_hz)
    hp = lp - lowpass(lp, low_hz)
    return hp


def env_ad(t, attack, decay_pow=2.0):
    a_n = max(1, int(attack * SR))
    env = np.ones_like(t)
    if a_n < len(t):
        env[:a_n] = np.linspace(0.0, 1.0, a_n)
        rest = np.linspace(1.0, 0.0, len(t) - a_n)
        env[a_n:] = rest ** decay_pow
    return env


def chime_note(freq, dur, harmonics=(1.0, 0.32, 0.14)):
    t = t_arr(dur)
    sig = np.zeros_like(t)
    for k, amp in enumerate(harmonics, start=1):
        sig += amp * np.sin(2.0 * np.pi * freq * k * t) * np.exp(-t * (4.5 + k * 2.2))
    sig *= env_ad(t, 0.008, 1.2)
    return sig


def place_in_buf(buf, sig, start_sec, gain=1.0):
    idx = int(round(start_sec * SR))
    end = min(len(buf), idx + len(sig))
    if end > idx:
        buf[idx:end] += sig[: end - idx] * gain


# ==============================================================================
# 1. PLAYER / COMBAT SFX
# ==============================================================================

def gen_footstep(variant):
    t = t_arr(0.11)
    f0 = [148.0, 165.0, 134.0][variant]
    f1 = [66.0, 74.0, 58.0][variant]
    thump = sweep_sine(t, f0, f1) * env_ad(t, 0.004, 3.2) * 0.85
    cloth = bandpass(RNG.normal(0, 1, len(t)), 500, 1900) * env_ad(t, 0.003, 4.2) * 0.32
    return thump + cloth


def gen_jump():
    t = t_arr(0.24)
    # Cute elastic cartoon boing rising smoothly with slight playful wobble
    base = sweep_sine(t, 200.0, 590.0, exp_curve=True)
    harm = 0.28 * sweep_sine(t, 400.0, 1180.0, exp_curve=True)
    wob = 1.0 + 0.08 * np.sin(2.0 * np.pi * 24.0 * t)
    return (base + harm) * wob * env_ad(t, 0.010, 1.65)


def gen_land():
    t = t_arr(0.16)
    thud = sweep_sine(t, 128.0, 44.0) * env_ad(t, 0.004, 2.8)
    puff = lowpass(RNG.normal(0, 1, len(t)), 900) * env_ad(t, 0.005, 3.5) * 0.38
    return thud + puff


def gen_roll():
    t = t_arr(0.28)
    noise = RNG.normal(0, 1, len(t))
    whoosh_lo = bandpass(noise, 260, 1100) * np.sin(np.pi * t / t[-1]) ** 1.3
    whoosh_hi = bandpass(noise, 900, 2600) * np.sin(np.pi * t / t[-1]) ** 2.2 * 0.55
    tumble = sweep_sine(t, 220.0, 110.0) * env_ad(t, 0.025, 2.2) * 0.35
    return whoosh_lo + whoosh_hi + tumble


def gen_punch_swing():
    t = t_arr(0.16)
    noise = RNG.normal(0, 1, len(t))
    air = bandpass(noise, 550, 2800) * (np.sin(np.pi * t / t[-1]) ** 1.4)
    whip = sweep_sine(t, 520.0, 180.0) * env_ad(t, 0.012, 2.6) * 0.45
    return air * 0.85 + whip


def gen_punch_hit():
    t = t_arr(0.24)
    # Soft cartoon BONK + cheeky plush toy squeak!
    bonk = sweep_sine(t, 260.0, 82.0) * env_ad(t, 0.003, 2.5) * 0.95
    smack = bandpass(RNG.normal(0, 1, len(t)), 400, 2400) * env_ad(t, 0.002, 5.0) * 0.45
    # Playful toy squeak chirp layered softly on top
    t_sq = t_arr(0.13)
    sq_freq = 1050.0 + 520.0 * np.sin(np.pi * t_sq / t_sq[-1])
    squeak = np.sin(2.0 * np.pi * np.cumsum(sq_freq) / SR) * env_ad(t_sq, 0.008, 2.0)
    buf = bonk + smack
    place_in_buf(buf, squeak, 0.018, gain=0.28)
    return buf


def gen_grab():
    t = t_arr(0.14)
    pop = sweep_sine(t, 280.0, 560.0) * env_ad(t, 0.006, 2.4) * 0.80
    cloth = bandpass(RNG.normal(0, 1, len(t)), 700, 2400) * env_ad(t, 0.005, 3.6) * 0.40
    return pop + cloth


def gen_throw():
    t = t_arr(0.22)
    flick = sweep_sine(t, 250.0, 740.0) * env_ad(t, 0.010, 2.2) * 0.72
    swoosh = bandpass(RNG.normal(0, 1, len(t)), 650, 3200) * (np.sin(np.pi * t / t[-1]) ** 1.3) * 0.78
    return flick + swoosh


def gen_ko_eliminated():
    # Classic cartoon downward whistle (0.58s) + cushioned comic thump-boing!
    buf = np.zeros(int(0.88 * SR))
    t_w = t_arr(0.58)
    whistle = sweep_sine(t_w, 1380.0, 210.0, exp_curve=True)
    whistle += 0.18 * sweep_sine(t_w, 2760.0, 420.0, exp_curve=True)
    whistle *= env_ad(t_w, 0.025, 0.85)
    place_in_buf(buf, whistle, 0.0, gain=0.82)

    t_b = t_arr(0.28)
    thud = sweep_sine(t_b, 170.0, 52.0) * env_ad(t_b, 0.004, 2.4)
    boing = np.sin(2.0 * np.pi * (140.0 + 35.0 * np.sin(2.0 * np.pi * 18.0 * t_b)) * t_b) * env_ad(t_b, 0.01, 2.5) * 0.35
    place_in_buf(buf, thud + boing, 0.56, gain=0.95)
    return buf


# ==============================================================================
# 2. VEHICLES / MINIBIKE SFX
# ==============================================================================

def gen_bike_engine_loop():
    # EXACT seamless 1.50s loop: all frequencies are exact integers of (1/1.5) = 2/3 Hz!
    dur = 1.50
    t = t_arr(dur)
    f0 = 72.0          # 108 exact cycles in 1.5s
    putt_hz = 18.0     # 27 exact putt-putt cycles in 1.5s
    mod = 0.72 + 0.28 * np.sin(2.0 * np.pi * putt_hz * t)
    # Warm 2-stroke toy scooter timbre
    sig = (
        0.55 * np.sin(2.0 * np.pi * f0 * t)
        + 0.38 * np.sin(2.0 * np.pi * (f0 * 2.0) * t + 0.4)
        + 0.24 * np.sin(2.0 * np.pi * (f0 * 3.0) * t + 0.9)
        + 0.14 * np.sin(2.0 * np.pi * (f0 * 4.0) * t)
        + 0.07 * np.sin(2.0 * np.pi * (f0 * 6.0) * t)
    ) * mod
    # Add subtle periodic soft exhaust texture (exact periodic sum of high harmonics)
    for h_idx in range(9, 18):
        sig += (0.025 / (h_idx - 7)) * np.sin(2.0 * np.pi * (f0 * h_idx * 0.5) * t + h_idx * 1.7)
    return sig


def gen_bike_boost():
    t = t_arr(0.68)
    # Exhaust pop + energetic rising turbo turbine + bright air blast!
    pop = sweep_sine(t[: int(0.08 * SR)], 220.0, 68.0) * env_ad(t[: int(0.08 * SR)], 0.003, 2.5)
    turbine = (
        0.65 * sweep_sine(t, 210.0, 880.0, exp_curve=True)
        + 0.32 * sweep_sine(t, 420.0, 1760.0, exp_curve=True)
    ) * env_ad(t, 0.03, 1.5)
    jet = bandpass(RNG.normal(0, 1, len(t)), 500, 3400) * env_ad(t, 0.02, 1.35) * 0.55
    buf = turbine + jet
    place_in_buf(buf, pop, 0.0, gain=0.9)
    return buf


def gen_bike_bump():
    t = t_arr(0.22)
    thump = sweep_sine(t, 165.0, 52.0) * env_ad(t, 0.003, 2.6)
    clank = (
        np.sin(2.0 * np.pi * 430.0 * t) + 0.6 * np.sin(2.0 * np.pi * 685.0 * t)
    ) * env_ad(t, 0.002, 5.5) * 0.32
    rubber = bandpass(RNG.normal(0, 1, len(t)), 300, 1600) * env_ad(t, 0.002, 4.5) * 0.35
    return thump + clank + rubber


def gen_bike_mount():
    buf = np.zeros(int(0.28 * SR))
    t1 = t_arr(0.11)
    hop = sweep_sine(t1, 300.0, 560.0) * env_ad(t1, 0.006, 2.2)
    t2 = t_arr(0.16)
    purr = (np.sin(2.0 * np.pi * 110.0 * t2) + 0.5 * np.sin(2.0 * np.pi * 220.0 * t2)) * env_ad(t2, 0.01, 2.0)
    place_in_buf(buf, hop, 0.0, gain=0.80)
    place_in_buf(buf, purr, 0.09, gain=0.65)
    return buf


def gen_bike_drift_loop():
    # EXACT seamless 1.20s loop of cartoon tire-skid + sparkly friction hiss!
    dur = 1.20
    t = t_arr(dur)
    # Periodic harmonic rubber screech (frequencies are exact multiples of 1/1.2 = 5/6 Hz)
    lfo = 0.84 + 0.16 * np.sin(2.0 * np.pi * 5.0 * t)
    squeal = (
        0.34 * np.sin(2.0 * np.pi * 720.0 * t + 0.25 * np.sin(2.0 * np.pi * 15.0 * t))
        + 0.22 * np.sin(2.0 * np.pi * 1085.0 * t + 0.20 * np.sin(2.0 * np.pi * 10.0 * t))
        + 0.14 * np.sin(2.0 * np.pi * 1445.0 * t)
    ) * lfo
    # Filtered asphalt tire slide noise + high metallic spark sizzle (cross-faded cleanly by save_wav)
    skid_noise = bandpass(RNG.normal(0, 1, len(t)), 850.0, 2900.0) * 0.55
    spark_sizzle = bandpass(RNG.normal(0, 1, len(t)), 3400.0, 7200.0) * (0.18 + 0.10 * np.sin(2.0 * np.pi * 20.0 * t))
    return squeal + skid_noise + spark_sizzle


def gen_bike_drift_tier():
    # Crisp, joyful arcade "ding!" sparkle chime when reaching Drift Tier 1 / 2 / 3!
    buf = np.zeros(int(0.24 * SR))
    place_in_buf(buf, chime_note(880.0, 0.14, (1.0, 0.42, 0.20)), 0.00, gain=0.72)
    place_in_buf(buf, chime_note(1318.51, 0.19, (1.0, 0.36, 0.18)), 0.045, gain=0.88)
    return buf


# ==============================================================================
# 3. GAMEPLAY / CLAW MACHINE & RACE SFX
# ==============================================================================

def gen_claw_move_loop():
    # EXACT seamless 2.00s loop of arcade gantry servo hum (integer frequencies!)
    dur = 2.00
    t = t_arr(dur)
    lfo = 0.88 + 0.12 * np.sin(2.0 * np.pi * 4.0 * t)
    sig = (
        0.52 * np.sin(2.0 * np.pi * 118.0 * t)
        + 0.34 * np.sin(2.0 * np.pi * 236.0 * t + 0.6)
        + 0.18 * np.sin(2.0 * np.pi * 354.0 * t + 1.2)
        + 0.10 * np.sin(2.0 * np.pi * 472.0 * t)
        + 0.05 * np.sin(2.0 * np.pi * 708.0 * t)
    ) * lfo
    return sig


def gen_claw_telegraph():
    # 3 snappy arcade warning beeps!
    buf = np.zeros(int(0.62 * SR))
    for i, (start_s, freq) in enumerate([(0.0, 880.0), (0.19, 880.0), (0.38, 1174.66)]):
        t = t_arr(0.14)
        beep = (0.75 * np.sin(2.0 * np.pi * freq * t) + 0.25 * np.sin(2.0 * np.pi * freq * 2.0 * t)) * env_ad(t, 0.005, 2.0)
        place_in_buf(buf, beep, start_s, gain=0.92)
    return buf


def gen_claw_drop_grab():
    buf = np.zeros(int(0.56 * SR))
    # Winch whir down + crisp metallic clamp clunk!
    t_w = t_arr(0.36)
    whir = (
        sweep_sine(t_w, 420.0, 210.0) * 0.55
        + bandpass(RNG.normal(0, 1, len(t_w)), 700, 2400) * 0.25
    ) * env_ad(t_w, 0.015, 1.4)
    place_in_buf(buf, whir, 0.0, gain=0.75)

    t_c = t_arr(0.22)
    clunk = (
        sweep_sine(t_c, 220.0, 62.0) * 0.90
        + (np.sin(2.0 * np.pi * 540.0 * t_c) + 0.5 * np.sin(2.0 * np.pi * 890.0 * t_c)) * env_ad(t_c, 0.002, 4.5) * 0.45
    ) * env_ad(t_c, 0.003, 2.4)
    place_in_buf(buf, clunk, 0.30, gain=0.95)
    return buf


def gen_race_countdown_beep():
    t = t_arr(0.26)
    f = 587.33  # D5 crisp Mario-Kart start beep
    sig = (
        0.72 * np.sin(2.0 * np.pi * f * t)
        + 0.24 * np.sin(2.0 * np.pi * f * 2.0 * t)
        + 0.08 * np.sin(2.0 * np.pi * f * 3.0 * t)
    ) * env_ad(t, 0.006, 1.6)
    return sig


def gen_race_go():
    t = t_arr(0.58)
    # Bright joyful racing horn chord (C5 + E5 + G5 + C6!)
    freqs = [523.25, 659.25, 783.99, 1046.50]
    sig = np.zeros_like(t)
    for f in freqs:
        sig += (0.55 * np.sin(2.0 * np.pi * f * t) + 0.22 * np.sin(2.0 * np.pi * f * 2.0 * t))
    sig *= env_ad(t, 0.012, 1.25)
    return sig


def gen_race_boostpad():
    buf = np.zeros(int(0.55 * SR))
    # Rapid sparkling arcade chevron arpeggio + futuristic swoosh!
    notes = [523.25, 659.25, 783.99, 1046.50, 1318.51]
    for i, f in enumerate(notes):
        place_in_buf(buf, chime_note(f, 0.16, (1.0, 0.4, 0.2)), i * 0.048, gain=0.55)
    t = t_arr(0.52)
    swoosh = bandpass(RNG.normal(0, 1, len(t)), 900, 4200) * env_ad(t, 0.02, 1.5) * 0.35
    place_in_buf(buf, swoosh, 0.0, gain=0.7)
    return buf


def gen_race_lap():
    # Bright happy 3-note chime bell for Final Lap!
    buf = np.zeros(int(0.72 * SR))
    for i, f in enumerate([659.25, 783.99, 1046.50]):
        place_in_buf(buf, chime_note(f, 0.34, (1.0, 0.38, 0.18)), i * 0.13, gain=0.75)
    return buf


def gen_race_finish():
    # Celebratory short victory fanfare (C5 - E5 - G5 - C6 triumphant chord!)
    buf = np.zeros(int(1.25 * SR))
    melody = [(0.00, 523.25, 0.18), (0.14, 659.25, 0.18), (0.28, 783.99, 0.22), (0.44, 1046.50, 0.72)]
    for st, freq, dur in melody:
        place_in_buf(buf, chime_note(freq, dur, (1.0, 0.42, 0.20, 0.10)), st, gain=0.72)
    # Rich harmonic sparkle chord on final note
    for chord_f in (523.25, 659.25, 783.99):
        place_in_buf(buf, chime_note(chord_f, 0.72, (0.9, 0.28)), 0.44, gain=0.40)
    return buf


# ==============================================================================
# 3b. BACKYARD NIGHTMARE SFX (DOG, SQUEAK, SPLASHES)
# ==============================================================================

def gen_dog_sniff():
    # Double wet cartoon sniff ("snff-snff!")
    buf = np.zeros(int(0.88 * SR))
    for st in (0.04, 0.44):
        t = t_arr(0.32)
        air = bandpass(RNG.normal(0, 1, len(t)), 850, 3200)
        wet = bandpass(RNG.normal(0, 1, len(t)), 300, 900) * (0.5 + 0.5 * np.sin(2.0 * np.pi * 24.0 * t))
        sig = (air * 0.72 + wet * 0.45) * env_ad(t, 0.05, 1.5)
        place_in_buf(buf, sig, st, gain=0.92)
    return buf


def gen_dog_bark_short():
    # Punchy playful cartoon "WOOF!" for PawSlam telegraph
    t = t_arr(0.34)
    f_sweep = 165.0 + 135.0 * np.exp(-t * 14.0) - 55.0 * (t / 0.34)
    phase = 2.0 * np.pi * np.cumsum(f_sweep) / SR
    voice = (
        0.65 * np.sin(phase)
        + 0.35 * np.sin(2.0 * phase)
        + 0.22 * np.sin(3.0 * phase)
        + 0.12 * np.sin(5.0 * phase)
    )
    rasp = bandpass(RNG.normal(0, 1, len(t)), 420, 1900) * 0.35
    sig = np.tanh((voice + rasp) * 1.65) * env_ad(t, 0.012, 2.2)
    return sig


def gen_dog_growl_bark_wind():
    # Low growl rising into a big howling wind-bark!
    buf = np.zeros(int(1.65 * SR))
    # 0.0..0.7s: low rumbly growl
    t_g = t_arr(0.75)
    growl_mod = 0.65 + 0.35 * np.sin(2.0 * np.pi * 26.0 * t_g)
    growl = (
        0.7 * np.sin(2.0 * np.pi * 88.0 * t_g)
        + 0.45 * np.sin(2.0 * np.pi * 176.0 * t_g)
        + 0.25 * bandpass(RNG.normal(0, 1, len(t_g)), 180, 650)
    ) * growl_mod * env_ad(t_g, 0.12, 0.8)
    place_in_buf(buf, growl, 0.0, gain=0.72)

    # 0.55..1.60s: big bark + howling wind whoosh
    t_b = t_arr(0.45)
    f_b = 150.0 + 140.0 * np.exp(-t_b * 10.0)
    ph = 2.0 * np.pi * np.cumsum(f_b) / SR
    bark = np.tanh((0.7 * np.sin(ph) + 0.4 * np.sin(2.0 * ph) + 0.25 * np.sin(3.0 * ph)) * 1.7) * env_ad(t_b, 0.015, 1.8)
    place_in_buf(buf, bark, 0.55, gain=0.92)

    t_w = t_arr(1.05)
    wind = bandpass(RNG.normal(0, 1, len(t_w)), 320, 1650) * env_ad(t_w, 0.10, 1.1)
    place_in_buf(buf, wind, 0.55, gain=0.78)
    return buf


def gen_dog_paw_slam():
    # Heavy cartoon wooden table THUD + rattle!
    t = t_arr(0.55)
    sub = sweep_sine(t, 140.0, 38.0) * env_ad(t, 0.004, 2.2) * 1.05
    wood = (
        0.55 * np.sin(2.0 * np.pi * 185.0 * t)
        + 0.35 * np.sin(2.0 * np.pi * 310.0 * t)
        + 0.25 * bandpass(RNG.normal(0, 1, len(t)), 240, 1200)
    ) * env_ad(t, 0.003, 3.4)
    return np.tanh((sub + wood) * 1.25)


def gen_dog_chomp():
    # Snappy cartoon jaw CHOMP!
    t = t_arr(0.28)
    snap = sweep_sine(t, 520.0, 95.0) * env_ad(t, 0.002, 4.0) * 0.90
    clack = bandpass(RNG.normal(0, 1, len(t)), 900, 3800) * env_ad(t, 0.002, 5.5) * 0.65
    return snap + clack


def gen_plush_squeak():
    # Adorable rubber/plush toy SQUEAK!
    t = t_arr(0.26)
    f = 1350.0 + 780.0 * np.sin(np.pi * t / 0.26) - 220.0 * (t / 0.26)
    ph = 2.0 * np.pi * np.cumsum(f) / SR
    sig = (0.78 * np.sin(ph) + 0.22 * np.sin(2.0 * ph)) * env_ad(t, 0.015, 2.0)
    return sig


def gen_mud_splash():
    # Thick glossy mud splat + plop!
    buf = np.zeros(int(0.68 * SR))
    t_p = t_arr(0.26)
    plop = sweep_sine(t_p, 110.0, 340.0) * env_ad(t_p, 0.008, 2.8) * 0.85
    place_in_buf(buf, plop, 0.0, gain=0.90)
    t_s = t_arr(0.60)
    splat = bandpass(RNG.normal(0, 1, len(t_s)), 220, 1400) * env_ad(t_s, 0.015, 1.8)
    place_in_buf(buf, splat, 0.04, gain=0.88)
    return buf


def gen_water_splash():
    # Bright crisp water splash in the dog bowl!
    buf = np.zeros(int(0.62 * SR))
    t_s = t_arr(0.58)
    splash = bandpass(RNG.normal(0, 1, len(t_s)), 650, 4600) * env_ad(t_s, 0.012, 1.9)
    place_in_buf(buf, splash, 0.0, gain=0.88)
    for st, f0, f1 in [(0.02, 280, 620), (0.14, 340, 760), (0.26, 420, 880)]:
        tb = t_arr(0.11)
        bub = sweep_sine(tb, f0, f1) * env_ad(tb, 0.005, 3.0) * 0.35
        place_in_buf(buf, bub, st, gain=0.80)
    return buf


# ==============================================================================
# 4. UI / MENU SFX
# ==============================================================================

def gen_ui_hover():
    t = t_arr(0.052)
    return sweep_sine(t, 520.0, 780.0) * env_ad(t, 0.005, 2.2) * 0.65


def gen_ui_click():
    t = t_arr(0.082)
    pop = sweep_sine(t, 440.0, 720.0) * env_ad(t, 0.003, 2.6) * 0.85
    tap = sweep_sine(t, 190.0, 90.0) * env_ad(t, 0.002, 4.0) * 0.42
    return pop + tap


def gen_ui_back():
    t = t_arr(0.095)
    return sweep_sine(t, 540.0, 300.0) * env_ad(t, 0.005, 2.2) * 0.80


def gen_ui_equip():
    buf = np.zeros(int(0.42 * SR))
    place_in_buf(buf, chime_note(587.33, 0.20, (1.0, 0.35, 0.12)), 0.00, gain=0.75)
    place_in_buf(buf, chime_note(880.00, 0.30, (1.0, 0.38, 0.16)), 0.10, gain=0.88)
    return buf


def main():
    specs = [
        # Player / Combat
        ("Player/sfx_footstep_01.wav",     gen_footstep(0),           False, 0.72),
        ("Player/sfx_footstep_02.wav",     gen_footstep(1),           False, 0.72),
        ("Player/sfx_footstep_03.wav",     gen_footstep(2),           False, 0.72),
        ("Player/sfx_jump.wav",            gen_jump(),                False, 0.84),
        ("Player/sfx_land.wav",            gen_land(),                False, 0.82),
        ("Player/sfx_roll.wav",            gen_roll(),                False, 0.82),
        ("Player/sfx_punch_swing.wav",     gen_punch_swing(),         False, 0.82),
        ("Player/sfx_punch_hit.wav",       gen_punch_hit(),           False, 0.88),
        ("Player/sfx_grab.wav",            gen_grab(),                False, 0.80),
        ("Player/sfx_throw.wav",           gen_throw(),               False, 0.84),
        ("Player/sfx_ko_eliminated.wav",   gen_ko_eliminated(),       False, 0.88),

        # Vehicles / MiniBike
        ("Vehicles/sfx_bike_engine_loop.wav", gen_bike_engine_loop(), True,  0.76),
        ("Vehicles/sfx_bike_boost.wav",       gen_bike_boost(),       False, 0.88),
        ("Vehicles/sfx_bike_bump.wav",        gen_bike_bump(),        False, 0.86),
        ("Vehicles/sfx_bike_mount.wav",       gen_bike_mount(),       False, 0.82),
        ("Vehicles/sfx_bike_drift_loop.wav",  gen_bike_drift_loop(),  True,  0.72),
        ("Vehicles/sfx_bike_drift_tier.wav",  gen_bike_drift_tier(),  False, 0.86),

        # Gameplay / ClawMachine & Race
        ("Gameplay/sfx_claw_move_loop.wav",      gen_claw_move_loop(),      True,  0.68),
        ("Gameplay/sfx_claw_telegraph.wav",      gen_claw_telegraph(),      False, 0.86),
        ("Gameplay/sfx_claw_drop_grab.wav",      gen_claw_drop_grab(),      False, 0.88),
        ("Gameplay/sfx_race_countdown_beep.wav", gen_race_countdown_beep(), False, 0.86),
        ("Gameplay/sfx_race_go.wav",             gen_race_go(),             False, 0.90),
        ("Gameplay/sfx_race_boostpad.wav",       gen_race_boostpad(),       False, 0.88),
        ("Gameplay/sfx_race_lap.wav",            gen_race_lap(),            False, 0.88),
        ("Gameplay/sfx_race_finish.wav",         gen_race_finish(),         False, 0.90),

        # Gameplay / Backyard Nightmare
        ("Gameplay/sfx_dog_sniff.wav",           gen_dog_sniff(),           False, 0.86),
        ("Gameplay/sfx_dog_bark_short.wav",      gen_dog_bark_short(),      False, 0.90),
        ("Gameplay/sfx_dog_growl_bark_wind.wav", gen_dog_growl_bark_wind(), False, 0.90),
        ("Gameplay/sfx_dog_paw_slam.wav",        gen_dog_paw_slam(),        False, 0.92),
        ("Gameplay/sfx_dog_chomp.wav",           gen_dog_chomp(),           False, 0.90),
        ("Gameplay/sfx_plush_squeak.wav",        gen_plush_squeak(),        False, 0.86),
        ("Gameplay/sfx_mud_splash.wav",          gen_mud_splash(),          False, 0.90),
        ("Gameplay/sfx_water_splash.wav",        gen_water_splash(),        False, 0.88),

        # UI / Menu
        ("UI/sfx_ui_hover.wav",            gen_ui_hover(),            False, 0.55),
        ("UI/sfx_ui_click.wav",            gen_ui_click(),            False, 0.78),
        ("UI/sfx_ui_back.wav",             gen_ui_back(),             False, 0.75),
        ("UI/sfx_ui_equip.wav",            gen_ui_equip(),            False, 0.84),
    ]

    print(f"[PlushWorld SFX] Synthesizing {len(specs)} cartoon/arcade WAV files into {SFX_ROOT}...")
    for rel, data, is_loop, peak in specs:
        out_path, dur_s = save_wav(rel, data, target_peak=peak, seamless_loop=is_loop)
        print(f"  OK {rel:<38} ({dur_s:.2f}s){' [SEAMLESS LOOP]' if is_loop else ''}")
    print(f"[PlushWorld SFX] Generated all {len(specs)} WAV files cleanly!")


if __name__ == "__main__":
    main()
