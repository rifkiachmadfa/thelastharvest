#!/usr/bin/env python3
"""
MARS: LAST HARVEST - generator audio prosedural (placeholder berkualitas layak game jam).

Semua suara DIBUAT dari nol lewat sintesis (sinus, noise, filter FFT), tanpa sampel pihak ketiga,
jadi bebas lisensi dan aman untuk build Windows/WebGL.

Cara pakai (dari root repository):
    python3 Tools/AudioGen/generate_mars_audio.py            # tulis ke Assets/Audio
    python3 Tools/AudioGen/generate_mars_audio.py --out /tmp/audio
Kebutuhan: python3, numpy, scipy (opsional), ffmpeg di PATH (untuk musik .ogg).

Nama file mengikuti aturan Mars > Audio > Auto-Assign Clips (lihat Assets/Editor/MarsAudioSetup.cs):
  SFX        <nama_sfxid_huruf_kecil>[_01,_02..]   contoh: door_open.wav
  Musik      music_mainmenu, music_gameplay, music_game_over, music_victory
  Ambience   ambience_habitat, ambience_outdoor
  Footstep   footstep_ground_NN, footstep_marsh_NN, footstep_suit_NN, footstep_default_NN
Hasil deterministik (seed tetap). Ubah parameter di bawah lalu jalankan lagi untuk mengganti suara.
"""
import argparse
import os
import subprocess
import wave

import numpy as np

SR = 44100
rng = np.random.default_rng(20261129)


# ----------------------------------------------------------------------------- dasar

def tt(d):
    return np.arange(int(round(d * SR))) / SR


def sine(f, d, ph=0.0):
    return np.sin(2 * np.pi * f * tt(d) + ph)


def sweep(f0, f1, d):
    t = tt(d)
    f = f0 * (f1 / f0) ** (t / d)
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def square(f, d, soft=6.0):
    return np.tanh(soft * np.sin(2 * np.pi * f * tt(d)))


def noise(d):
    return rng.standard_normal(int(round(d * SR)))


def filt(x, lo=None, hi=None, order=4):
    """Filter zero-phase lewat FFT (high-pass pada lo, low-pass pada hi). Aman untuk loop (sirkular)."""
    n = len(x)
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(n, 1.0 / SR)
    g = np.ones_like(f)
    if hi:
        g *= 1.0 / np.sqrt(1.0 + (f / hi) ** (2 * order))
    if lo:
        ff = np.maximum(f, 1e-9)
        g *= 1.0 / np.sqrt(1.0 + (lo / ff) ** (2 * order))
        g[0] = 0.0
    return np.fft.irfft(spec * g, n)


def ad(d, a, dec):
    """Envelope: attack linear a detik, lalu meluruh eksponensial (konstanta waktu dec)."""
    t = tt(d)
    return np.minimum(t / max(a, 1e-4), 1.0) * np.exp(-np.maximum(t - a, 0) / dec)


def fade(x, ms=4.0, tail_ms=None):
    x = x.copy()
    n = int(SR * ms / 1000)
    m = int(SR * (tail_ms if tail_ms is not None else ms) / 1000)
    n = min(n, len(x) // 2)
    m = min(m, len(x) // 2)
    if n > 0:
        x[:n] *= np.linspace(0, 1, n)
    if m > 0:
        x[-m:] *= np.linspace(1, 0, m)
    return x


def peak(x, level=0.8):
    p = np.max(np.abs(x))
    return x * (level / p) if p > 0 else x


def mf(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


def bell(f, d, dec, gain=1.0):
    t = tt(d)
    y = (np.sin(2 * np.pi * f * t) + 0.35 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t / (dec * 0.4))
         + 0.15 * np.sin(2 * np.pi * f * 5.4 * t) * np.exp(-t / (dec * 0.2)))
    return gain * y * ad(d, 0.004, dec)


def chime(f, d, dec=0.25, gain=1.0):
    t = tt(d)
    y = np.sin(2 * np.pi * f * t) + 0.25 * np.sin(2 * np.pi * 2 * f * t) * np.exp(-t / (dec * 0.5))
    return gain * y * ad(d, 0.003, dec)


def beep(f, d, gain=1.0, sq=False):
    y = square(f, d, 4.0) * 0.6 if sq else sine(f, d)
    return gain * fade(y, 3) * 1.0


def thump(f0, f1, d, dec=0.08, gain=1.0):
    return gain * sweep(f0, f1, d) * ad(d, 0.002, dec)


def tick(d=0.03, lo=1500, hi=7000, gain=1.0):
    return gain * filt(noise(d), lo, hi) * ad(d, 0.0005, d / 4)


def burst(d, lo, hi, dec=None, a=0.004, gain=1.0):
    dec = dec or d / 3
    return gain * filt(noise(d), lo, hi) * ad(d, a, dec)


def layer(total, parts, wrap=False):
    """parts: list (suara, mulai_detik, gain). wrap=True: ekor yang melewati batas dibungkus ke awal (untuk loop)."""
    out = np.zeros(int(round(total * SR)))
    n = len(out)
    for snd, start, g in parts:
        s = int(round(start * SR))
        if wrap:
            idx = (np.arange(len(snd)) + s) % n
            np.add.at(out, idx, snd * g)
        else:
            if s < 0:  # mulai sebelum 0: buang bagian awal
                snd, s = snd[-s:], 0
            e = min(n, s + len(snd))
            if e > s:
                out[s:e] += snd[: e - s] * g
    return out


def seq(notes, step, ndur, fn, gain=1.0):
    """Urutan nada: notes (Hz), tiap step detik, fn(f, durasi) -> suara."""
    total = step * (len(notes) - 1) + ndur
    return layer(total, [(fn(f, ndur), i * step, gain) for i, f in enumerate(notes)])


def echo(x, delay, fb, n=4, wrap=False):
    out = x.copy()
    for i in range(1, n + 1):
        s = int(delay * SR * i)
        sh = np.roll(x, s) if wrap else np.concatenate([np.zeros(s), x])[: len(x)]
        out += sh * (fb ** i)
    return out


# ----------------------------------------------------------------------------- penulisan

class Writer:
    def __init__(self, out):
        self.out = out
        self.count = 0
        self.report = []

    def _path(self, sub, name, ext):
        folder = os.path.join(self.out, sub)
        os.makedirs(folder, exist_ok=True)
        return os.path.join(folder, name + "." + ext)

    def wav(self, sub, name, x, level=0.8, sr=None, fade_ms=3.0, loop=False):
        x = peak(np.asarray(x, dtype=np.float64), level)
        if not loop:
            x = fade(x, fade_ms, max(fade_ms, 8))
        pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
        path = self._path(sub, name, "wav")
        with wave.open(path, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(sr or SR)
            w.writeframes(pcm.tobytes())
        self.count += 1
        self.report.append((path, len(pcm) / float(sr or SR), os.path.getsize(path)))

    def ogg(self, sub, name, stereo, level=0.85, quality=4):
        st = np.asarray(stereo, dtype=np.float64)
        p = np.max(np.abs(st))
        st = st * (level / p)
        pcm = (np.clip(st, -1, 1) * 32767).astype("<i2")
        raw = self._path(sub, name, "tmp.wav")
        with wave.open(raw, "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(pcm.T.copy().tobytes() if pcm.shape[0] == 2 else pcm.tobytes())
        path = self._path(sub, name, "ogg")
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", raw, "-c:a", "libvorbis",
                        "-q:a", str(quality), path], check=True)
        os.remove(raw)
        self.count += 1
        self.report.append((path, st.shape[1] / float(SR), os.path.getsize(path)))


# ----------------------------------------------------------------------------- SFX

def pneumatic(d, gain=1.0, lo=2500, hi=9000):
    return burst(d, lo, hi, dec=d * 0.35, a=0.02, gain=gain)


def clank(f=420, d=0.18, gain=1.0):
    return gain * (bell(f, d, 0.06) + 0.6 * thump(140, 70, d, 0.05))


def spin(f0, f1, d, gain=1.0):
    y = sweep(f0, f1, d) + 0.5 * sweep(f0 * 2, f1 * 2, d)
    y *= np.minimum(1, tt(d) / 0.05) * np.minimum(1, (d - tt(d)) / 0.1)
    return gain * y


def build_sfx(w):
    S = "SFX"
    ui_click = lambda f, g: layer(0.07, [(sine(f, 0.05) * ad(0.05, 0.001, 0.012), 0, 1), (tick(0.01, 3000, 9000), 0, g)])

    for i, f in enumerate((1750, 1950), 1):
        w.wav(S, "ui_click_%02d" % i, ui_click(f, 0.4))
    w.wav(S, "ui_hover", sine(1300, 0.04) * ad(0.04, 0.002, 0.012), 0.45)
    w.wav(S, "ui_back", sweep(1000, 600, 0.08) * ad(0.08, 0.002, 0.04))
    w.wav(S, "ui_denied", layer(0.3, [(beep(190, 0.09, sq=True), 0, 1), (beep(160, 0.13, sq=True), 0.12, 1)]))
    w.wav(S, "ui_select", layer(0.16, [(chime(1100, 0.1, 0.05), 0, 1), (chime(1650, 0.1, 0.06), 0.06, 1)]))
    w.wav(S, "ui_panel_open", layer(0.22, [(sweep(400, 1000, 0.14) * ad(0.14, 0.005, 0.1) * 0.6, 0, 1),
                                           (burst(0.15, 2000, 7000, gain=0.25), 0, 1)]))
    w.wav(S, "ui_panel_close", layer(0.2, [(sweep(950, 380, 0.13) * ad(0.13, 0.005, 0.08) * 0.6, 0, 1),
                                           (burst(0.12, 2000, 6000, gain=0.2), 0, 1)]))

    # Pintu dan airlock
    thunk = thump(110, 55, 0.2, 0.07)
    servo = sweep(220, 340, 0.45) * 0.18 * np.minimum(1, (0.45 - tt(0.45)) / 0.1)
    w.wav(S, "door_open", layer(0.8, [(thunk, 0, 0.8), (pneumatic(0.5, 0.55), 0.03, 1), (servo, 0.08, 1)]))
    w.wav(S, "door_close", layer(0.8, [(servo[::-1], 0, 1), (pneumatic(0.4, 0.45), 0.02, 1), (thunk, 0.42, 1.0)]))
    w.wav(S, "door_denied", layer(0.55, [(beep(240, 0.14, sq=True), 0, 1), (beep(240, 0.14, sq=True), 0.2, 1),
                                         (thump(100, 60, 0.12, 0.05), 0, 0.6)]))
    w.wav(S, "airlock_exit", layer(2.2, [(clank(300, 0.25), 0, 0.9), (pneumatic(1.5, 0.8, 1500, 7000), 0.3, 1),
                                         (spin(120, 70, 1.0, 0.25), 0.2, 1), (thunk, 1.9, 0.9)]))
    w.wav(S, "airlock_enter", layer(2.2, [(thunk, 0, 0.9), (pneumatic(1.5, 0.8, 1200, 6000)[::-1], 0.1, 1),
                                          (spin(70, 130, 1.0, 0.25), 0.3, 1), (clank(330, 0.25), 1.85, 0.9)]))

    # Astronaut suit
    rustle = lambda d, g=1.0: filt(noise(d), 400, 3500) * ad(d, 0.01, d / 3) * g
    w.wav(S, "suit_equip", layer(1.2, [(rustle(0.35, 0.8), 0, 1), (tick(0.015), 0.4, 0.9), (clank(900, 0.1, 0.5), 0.55, 1),
                                       (rustle(0.3, 0.6), 0.65, 1), (pneumatic(0.35, 0.5), 0.9, 1)]))
    w.wav(S, "suit_unequip", layer(1.1, [(pneumatic(0.3, 0.5), 0, 1), (clank(850, 0.1, 0.5), 0.3, 1),
                                         (rustle(0.4, 0.8), 0.4, 1), (tick(0.015), 0.85, 0.8)]))
    w.wav(S, "suit_refill", layer(1.6, [(burst(1.3, 1500, 7000, dec=0.8, a=0.05, gain=0.7), 0, 1),
                                        (sweep(300, 800, 1.2) * 0.12 * ad(1.2, 0.2, 1.0), 0, 1),
                                        (tick(0.02), 0, 1), (beep(1200, 0.08, 0.5), 1.35, 1)]))
    # napas loop 4 detik: tarik napas + hembus (filter noise bermodulasi), sirkular
    d = 4.0
    t = tt(d)
    breath = filt(noise(d), 250, 2600) * (np.exp(-((t - 1.0) / 0.55) ** 2) * 0.8 + np.exp(-((t - 2.9) / 0.7) ** 2))
    w.wav(S, "suit_breath_loop", breath, 0.6, loop=True)
    w.wav(S, "suit_oxygen_low", layer(0.5, [(beep(880, 0.12, sq=True), 0, 0.7), (beep(880, 0.12, sq=True), 0.2, 0.7)]))
    w.wav(S, "suit_oxygen_critical", layer(0.7, [(beep(1180, 0.09, sq=True), i * 0.17, 0.8) for i in range(3)]))
    w.wav(S, "suit_oxygen_empty", layer(1.8, [(sweep(900, 220, 1.5) * 0.7, 0, 1), (burst(1.5, 1500, 6000, dec=0.7, gain=0.25), 0, 1)]))

    # Water Purifier
    w.wav(S, "purifier_open", layer(0.6, [(clank(380, 0.2), 0, 1), (rustle(0.25, 0.4), 0.15, 1)]))
    w.wav(S, "purifier_start", layer(1.2, [(spin(70, 220, 1.0, 0.7), 0, 1), (clank(500, 0.15, 0.7), 0, 1),
                                           (burst(0.6, 800, 4000, gain=0.2), 0.3, 1)]))
    d = 3.0
    t = tt(d)
    bub = filt(noise(d), 300, 1400) * (0.5 + 0.5 * np.sin(2 * np.pi * 6 * t) ** 2)
    hum = sum(np.sin(2 * np.pi * f * t) / (i + 1) for i, f in enumerate((110, 220, 330, 440)))
    w.wav(S, "purifier_loop", hum * 0.5 + bub * 0.5 * (0.6 + 0.4 * np.sin(2 * np.pi * 2 * t)), 0.55, loop=True)
    w.wav(S, "purifier_done", layer(1.2, [(chime(880, 0.6, 0.18), 0, 1), (chime(1320, 0.6, 0.2), 0.14, 1),
                                          (chime(1760, 0.7, 0.25), 0.28, 1), (pneumatic(0.5, 0.3), 0, 1)]))

    # Oxygen Generator
    w.wav(S, "generator_open", layer(0.6, [(clank(300, 0.2), 0, 1), (rustle(0.2, 0.3), 0.15, 1)]))
    w.wav(S, "generator_on", layer(1.3, [(spin(50, 130, 1.0, 0.8), 0, 1), (burst(0.15, 1000, 8000, gain=0.6), 0, 1),
                                         (beep(1000, 0.07, 0.4), 1.0, 1)]))
    w.wav(S, "generator_off", layer(1.3, [(spin(130, 40, 1.1, 0.8), 0, 1), (beep(600, 0.1, 0.4), 0, 1),
                                          (thump(90, 45, 0.2, 0.08), 1.0, 0.8)]))
    d = 2.0
    t = tt(d)
    gen = sum(np.sin(2 * np.pi * f * t) * a for f, a in ((60, 1.0), (120, 0.6), (180, 0.35), (240, 0.2)))
    gen *= 0.75 + 0.25 * np.sin(2 * np.pi * 8 * t)
    gen += 0.2 * filt(noise(d), 800, 3000)
    w.wav(S, "generator_loop", gen, 0.55, loop=True)

    # Solar panel
    w.wav(S, "solar_panel_open", layer(0.4, [(clank(700, 0.1, 0.6), 0, 1), (beep(1400, 0.07, 0.5), 0.1, 1),
                                             (beep(1800, 0.07, 0.5), 0.2, 1)]))
    spark = lambda: layer(0.12, [(tick(0.012, 2000, 9000), rng.uniform(0, 0.1), 1) for _ in range(3)])
    w.wav(S, "solar_damaged", layer(1.3, [(spark(), i * 0.12, 1) for i in range(7)] +
                                    [(sweep(500, 110, 1.0) * 0.4 * ad(1.0, 0.01, 0.5), 0.1, 1),
                                     (burst(0.8, 1500, 9000, dec=0.2, gain=0.35), 0, 1)]))
    w.wav(S, "solar_repaired", layer(1.6, [(chime(f, 0.6, 0.22), i * 0.1, 1) for i, f in enumerate((660, 880, 1100, 1320, 1760))] +
                                     [(spin(80, 160, 1.0, 0.25), 0, 1), (spark(), 0, 1)]))

    # Storage
    lid = layer(0.7, [(burst(0.35, 150, 1800, dec=0.15, gain=0.6), 0, 1), (thump(120, 70, 0.15, 0.06), 0.3, 0.9)])
    w.wav(S, "storage_open", lid)
    w.wav(S, "storage_close", layer(0.7, [(thump(130, 60, 0.18, 0.07), 0, 1), (burst(0.3, 150, 1500, gain=0.4), 0.02, 1)]))
    for i in (1, 2):
        w.wav(S, "storage_store_%02d" % i, layer(0.3, [(thump(160 - i * 20, 80, 0.14, 0.05), 0, 1),
                                                       (rustle(0.15, 0.4), 0, 1)]))
        w.wav(S, "storage_take_%02d" % i, layer(0.3, [(rustle(0.15, 0.5), 0, 1), (thump(200 + i * 25, 110, 0.1, 0.04), 0.1, 0.7)]))

    # Farming
    dirt = lambda d, g=1.0: burst(d, 80, 900, dec=d * 0.4, gain=g)
    w.wav(S, "farm_plant", layer(0.5, [(dirt(0.2, 1.0), 0, 1), (rustle(0.25, 0.4), 0.05, 1), (thump(120, 70, 0.1, 0.04), 0.02, 0.6)]))
    d = 1.0
    t = tt(d)
    pour = filt(noise(d), 700, 5500) * np.minimum(1, t / 0.1) * np.minimum(1, (d - t) / 0.2)
    pour *= 0.7 + 0.3 * np.sin(2 * np.pi * 14 * t + 1.3 * np.sin(2 * np.pi * 3 * t))
    w.wav(S, "farm_water", layer(1.1, [(pour, 0, 0.8)] + [(chime(rng.uniform(1100, 2400), 0.1, 0.03, 0.4), rng.uniform(0.1, 0.9), 1) for _ in range(5)]))
    w.wav(S, "farm_grow", seq([523, 659, 784], 0.12, 0.4, lambda f, dd: chime(f, dd, 0.2), 0.8))
    w.wav(S, "farm_ready", layer(0.9, [(chime(784, 0.6, 0.2), 0, 1), (chime(1047, 0.7, 0.25), 0.15, 1), (chime(1568, 0.7, 0.3), 0.3, 0.8)]))
    for i in (1, 2):
        w.wav(S, "farm_harvest_%02d" % i, layer(0.6, [(thump(260, 120, 0.1, 0.04), 0, 0.8), (rustle(0.3, 0.6), 0.02, 1),
                                                       (chime(880 + i * 120, 0.3, 0.1, 0.6), 0.18, 1)]))
    w.wav(S, "farm_denied", layer(0.35, [(beep(210, 0.09, sq=True), 0, 0.8), (beep(170, 0.12, sq=True), 0.11, 0.8)]))

    # Es dan item
    d = 1.6
    pick = [(layer(0.12, [(thump(900, 300, 0.05, 0.02), 0, 1), (tick(0.05, 2500, 9000), 0, 0.9)]), i * 0.4 + rng.uniform(0, 0.02), 1) for i in range(4)]
    pick += [(chime(rng.uniform(2200, 4200), 0.1, 0.03, 0.2), 0.05 + i * 0.4 + rng.uniform(0, 0.2), 1) for i in range(4)]
    w.wav(S, "ice_gather_loop", layer(d, pick, wrap=True), 0.7, loop=True)
    w.wav(S, "ice_gather_done", layer(0.9, [(tick(0.09, 2500, 10000), 0, 1.0), (thump(700, 200, 0.08, 0.03), 0, 0.7)] +
                                      [(chime(f, 0.5, 0.15, 0.5), 0.1 + i * 0.07, 1) for i, f in enumerate((2093, 2637, 3136))]))
    for i in (1, 2):
        bites = [(burst(0.07, 500 + i * 100, 5000, dec=0.02, a=0.001, gain=1.0), k * 0.16, 1) for k in range(3)]
        w.wav(S, "item_eat_%02d" % i, layer(0.6, bites))

    # Minigame kabel
    w.wav(S, "wiring_open", seq([700, 1000, 1400], 0.06, 0.07, lambda f, dd: beep(f, dd, 0.7)))
    w.wav(S, "wiring_grab", layer(0.1, [(tick(0.012, 2000, 8000), 0, 1), (thump(500, 250, 0.06, 0.02), 0, 0.5)]))
    w.wav(S, "wiring_connect", layer(0.35, [(tick(0.015, 2500, 9000), 0, 1), (chime(1500, 0.3, 0.08), 0.02, 0.8)]))
    w.wav(S, "wiring_wrong", layer(0.4, [(beep(150, 0.3, sq=True), 0, 0.8), (burst(0.15, 1500, 8000, gain=0.3), 0, 1)]))
    w.wav(S, "wiring_success", seq([523, 659, 784, 1047], 0.09, 0.5, lambda f, dd: chime(f, dd, 0.2)))

    # Dialog
    w.wav(S, "dialogue_open", layer(0.18, [(sweep(500, 800, 0.1) * ad(0.1, 0.005, 0.05), 0, 0.8)]))
    w.wav(S, "dialogue_next", tick(0.04, 1800, 6000) * 0.8 + sine(900, 0.04) * ad(0.04, 0.001, 0.012) * 0.3)
    w.wav(S, "dialogue_close", sweep(800, 450, 0.1) * ad(0.1, 0.005, 0.05), 0.8)
    w.wav(S, "dialogue_blip", sine(620, 0.03) * ad(0.03, 0.001, 0.015), 0.6)
    w.wav(S, "dialogue_tars_open", layer(0.3, [(beep(900, 0.08, 0.7, True), 0, 1), (beep(1300, 0.1, 0.7, True), 0.1, 1)]))
    w.wav(S, "dialogue_tars_blip", square(1000, 0.03, 5) * ad(0.03, 0.001, 0.02), 0.5)

    # TARS
    w.wav(S, "tars_notify", layer(0.6, [(chime(1000, 0.3, 0.12), 0, 1), (chime(1400, 0.4, 0.16), 0.15, 1)]))
    w.wav(S, "tars_warning", layer(0.8, [(beep(700, 0.13, sq=True), i * 0.2, 0.8) for i in range(3)]))
    w.wav(S, "tars_critical", layer(0.9, [(beep(1250, 0.08, sq=True), i * 0.12, 0.9) for i in range(5)]))

    # Survival
    sir = lambda lo, hi, cycles, per: np.concatenate([sweep(lo, hi, per / 2), sweep(hi, lo, per / 2)] * cycles)
    w.wav(S, "alert_warning", sir(600, 820, 2, 0.7) * 0.7, 0.7)
    w.wav(S, "alert_critical", sir(900, 1350, 3, 0.5) * 0.7, 0.8)
    beat = lambda: layer(0.9, [(thump(75, 38, 0.2, 0.07), 0, 1), (thump(65, 35, 0.22, 0.08), 0.28, 0.8)])
    w.wav(S, "survival_heartbeat", beat(), 0.9)
    w.wav(S, "survival_hurt", layer(0.5, [(thump(230, 70, 0.25, 0.08), 0, 1), (burst(0.25, 200, 3000, dec=0.07, gain=0.6), 0, 1)]))
    w.wav(S, "survival_game_over", layer(2.4, [(chime(f, 1.4, 0.5), i * 0.35, 0.9) for i, f in enumerate((440, 349, 294, 220))] +
                                         [(spin(110, 40, 2.0, 0.3), 0, 1)]))

    # Hari dan tidur
    w.wav(S, "day_start", seq([392, 523, 659], 0.35, 1.2, lambda f, dd: chime(f, dd, 0.5), 0.9))
    w.wav(S, "day_end", seq([659, 523, 392], 0.35, 1.2, lambda f, dd: chime(f, dd, 0.5), 0.9))
    w.wav(S, "sleep_start", layer(2.4, [(sweep(220, 55, 2.2) * ad(2.2, 0.1, 1.2) * 0.8, 0, 1),
                                        (filt(noise(2.2), 100, 900) * ad(2.2, 0.3, 1.0) * 0.3, 0, 1)]))
    w.wav(S, "sleep_wake_up", layer(2.0, [(sweep(70, 260, 1.6) * ad(1.6, 0.6, 1.0) * 0.5, 0, 1),
                                          (chime(784, 0.8, 0.3), 1.0, 0.8), (chime(1047, 0.8, 0.35), 1.2, 0.7),
                                          (beep(1500, 0.06, 0.3), 0.4, 1), (beep(1500, 0.06, 0.3), 0.7, 1)]))

    # Tutorial dan ending
    w.wav(S, "tutorial_step_done", layer(0.5, [(chime(1047, 0.4, 0.15), 0, 1), (chime(1568, 0.4, 0.2), 0.09, 0.9)]))
    w.wav(S, "tutorial_complete", seq([523, 659, 784, 1047, 1319], 0.11, 0.8, lambda f, dd: chime(f, dd, 0.3), 0.8))
    arp = seq([523, 659, 784, 1047, 1319, 1568], 0.18, 1.6, lambda f, dd: chime(f, dd, 0.5), 0.8)
    pad = sum(np.sin(2 * np.pi * f * tt(3.6)) for f in (261.6, 329.6, 392.0, 523.3)) * ad(3.6, 0.5, 1.4) * 0.25
    w.wav(S, "ending_victory", layer(3.6, [(arp, 0, 1), (pad, 0.9, 1)]))


def build_footsteps(w):
    F = "Footsteps"
    for i in range(1, 4):  # lantai habitat: logam
        f = 380 + i * 60 + rng.uniform(-20, 20)
        w.wav(F, "footstep_ground_%02d" % i,
              layer(0.2, [(thump(190, 80, 0.12, 0.04), 0, 0.9), (tick(0.025, 1200, 6000), 0, 0.5),
                          (bell(f * 3, 0.1, 0.03, 0.15), 0, 1)]), 0.6)
    for i in range(1, 4):  # tanah Mars: pasir kering
        w.wav(F, "footstep_marsh_%02d" % i,
              layer(0.25, [(burst(0.15, 300, 3500, dec=0.05, a=0.003, gain=1.0), 0, 1),
                           (burst(0.1, 100, 600, dec=0.04, gain=0.8), 0.01, 1),
                           (burst(0.06, 1500, 6000, dec=0.02, gain=0.3), 0.06 + 0.01 * i, 1)]), 0.55)
    for i in range(1, 4):  # lapisan suit (dimainkan bersama langkah)
        w.wav(F, "footstep_suit_%02d" % i,
              layer(0.22, [(burst(0.14, 500, 4500, dec=0.05, gain=0.8), 0, 1), (tick(0.01, 3000, 9000), 0.06, 0.4)]), 0.4)
    for i in range(1, 4):  # fallback
        w.wav(F, "footstep_default_%02d" % i,
              layer(0.2, [(thump(170, 75, 0.12, 0.045), 0, 0.9), (burst(0.1, 400, 3000, dec=0.03, gain=0.5), 0, 1)]), 0.55)


# ----------------------------------------------------------------------------- ambience (22.05 kHz, loop sempurna)

def build_ambience(w):
    global SR
    keep = SR
    SR = 22050
    try:
        # Habitat: dengung mesin + hembusan ventilasi + bunyi klik jauh. 20 dtk.
        d = 20.0
        t = tt(d)
        hum = sum(np.sin(2 * np.pi * f * t + p) * a for f, a, p in
                  ((50, 1.0, 0), (100, 0.55, 1), (150, 0.3, 2), (200, 0.12, 3)))
        hum *= 0.8 + 0.2 * np.sin(2 * np.pi * 3 / d * t)  # 3 siklus: periodik
        vent = filt(noise(d), 180, 1600) * (0.55 + 0.45 * np.sin(2 * np.pi * 2 / d * t + 0.7))
        clicks = layer(d, [(layer(0.05, [(tick(0.01, 2000, 8000, 0.5), 0, 1), (chime(1800, 0.05, 0.015, 0.15), 0, 0.4)]), pos, 1)
                           for pos in (2.7, 6.1, 11.3, 15.8)], wrap=True)
        amb = peak(hum, 1.0) * 0.55 + peak(vent, 1.0) * 0.32 + clicks * 0.25
        w.wav("Ambience", "ambience_habitat", amb, 0.5, sr=SR, loop=True)

        # Outdoor: angin Mars berhembus + siulan tipis + gemuruh rendah. 24 dtk.
        d = 24.0
        t = tt(d)
        gust = 0.55 + 0.25 * np.sin(2 * np.pi * 2 / d * t) + 0.15 * np.sin(2 * np.pi * 5 / d * t + 1.1) \
            + 0.1 * np.sin(2 * np.pi * 9 / d * t + 2.0)
        wind = filt(noise(d), 120, 1500) * gust
        whistle = filt(noise(d), 700, 1800, order=6) * (0.35 + 0.35 * np.sin(2 * np.pi * 3 / d * t + 0.4)) ** 2
        rumble = filt(noise(d), 25, 110) * (0.7 + 0.3 * np.sin(2 * np.pi * 1 / d * t))
        dust = filt(noise(d), 2500, 8000) * 0.12 * gust
        amb = peak(wind, 1) * 0.6 + peak(whistle, 1) * 0.15 + peak(rumble, 1) * 0.3 + peak(dust, 1) * 0.08
        w.wav("Ambience", "ambience_outdoor", amb, 0.5, sr=SR, loop=True)
    finally:
        SR = keep


# ----------------------------------------------------------------------------- musik

def pad_voice(f, d, det, sr_total, start, buf, gain=1.0, wrap=True, atk=1.5, rel=2.0):
    t = tt(d)
    y = sum(np.sin(2 * np.pi * f * (1 + det) * h * t) / (h ** 1.4) for h in range(1, 6))
    env = np.minimum(t / atk, 1) * np.minimum((d - t) / rel, 1)
    s = int(start * SR)
    n = len(buf)
    idx = (np.arange(len(y)) + s) % n if wrap else np.arange(len(y)) + s
    ok = (idx < n) & (idx >= 0)
    np.add.at(buf, idx[ok], (y * env * gain)[ok])


def music(chords, per, bells, bass_gain, pulse, loop, seed, bell_gap, bell_oct=12, total_extra=0.0, pad_gain=0.20):
    r = np.random.default_rng(seed)
    total = per * len(chords) + total_extra
    n = int(total * SR)
    L, R = np.zeros(n), np.zeros(n)
    for k, ch in enumerate(chords):
        st = k * per
        for m in ch:
            pad_voice(mf(m), per + 2.0, +0.0030, total, st - 1.0, L, pad_gain, loop)
            pad_voice(mf(m), per + 2.0, -0.0030, total, st - 1.0, R, pad_gain, loop)
        root = mf(ch[0] - 12)
        bass = sine(root, per + 0.5) * np.minimum(tt(per + 0.5) / 0.8, 1) * np.minimum((per + 0.5 - tt(per + 0.5)) / 1.2, 1) * bass_gain
        L += layer(total, [(bass, st - 0.2, 1)], wrap=loop)
        R += layer(total, [(bass, st - 0.2, 1)], wrap=loop)
        if pulse:
            for b in np.arange(0, per, pulse):
                p = thump(root * 1.0, root * 0.6, 0.5, 0.18) * 0.5
                L += layer(total, [(p, st + b, 1)], wrap=loop)
                R += layer(total, [(p, st + b, 1)], wrap=loop)
        t0 = 0.0
        while t0 < per:
            note = mf(r.choice(ch) + bell_oct + (12 if r.random() < 0.3 else 0))
            b = bell(note, 2.5, 0.7, 0.5 * r.uniform(0.6, 1.0))
            pan = r.uniform(0.2, 0.8)
            L += layer(total, [(b, st + t0, 1 - pan)], wrap=loop)
            R += layer(total, [(b, st + t0, pan)], wrap=loop)
            t0 += bell_gap * r.uniform(0.8, 1.4) if bells else per
    if bells:
        pass
    delay = 0.46
    L2 = echo(L, delay, 0.35, 3, loop)
    R2 = echo(R, delay * 1.3, 0.35, 3, loop)
    stereo = np.stack([L2, R2])
    if not loop:
        fo = int(3.0 * SR)
        stereo[:, -fo:] *= np.linspace(1, 0, fo)
        stereo[:, : int(0.05 * SR)] *= np.linspace(0, 1, int(0.05 * SR))
    return stereo


def build_music(w):
    M = "Music"
    # Menu utama: A minor, hangat dan tenang. 32 dtk (4 akor x 8 dtk)
    am, f, c, g = [57, 64, 69, 72], [53, 60, 65, 69], [48, 55, 64, 67], [55, 62, 67, 71]
    w.ogg(M, "music_mainmenu", music([am, f, c, g], 8.0, True, 0.25, 0, True, 11, 2.2))
    # Gameplay: D minor, luas dan tenang, denyut halus (tidak mengganggu selama 70 menit). 48 dtk
    dm, bb, gm, a7, f2, c2 = [50, 57, 62, 65], [46, 53, 62, 65], [55, 58, 62, 65], [57, 61, 64, 67], [53, 57, 60, 65], [48, 52, 55, 64]
    w.ogg(M, "music_gameplay", music([dm, bb, f2, c2, gm, a7], 8.0, True, 0.22, 4.0, True, 23, 3.4, pad_gain=0.17), level=0.8)
    # Game Over (tidak loop): turun, minor
    w.ogg(M, "music_game_over", music([[57, 60, 64], [53, 56, 60], [50, 53, 57]], 3.6, True, 0.3, 0, False, 37, 2.8, bell_oct=0, total_extra=2.0))
    # Victory (tidak loop): naik, mayor
    w.ogg(M, "music_victory", music([[48, 52, 55, 64], [55, 59, 62, 67], [57, 60, 64, 69], [53, 57, 60, 69], [48, 52, 55, 72]],
                                    3.0, True, 0.25, 0, False, 41, 1.0, total_extra=2.5))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default="Assets/Audio", help="folder tujuan (default Assets/Audio)")
    ap.add_argument("--skip-music", action="store_true", help="lewati musik (tidak butuh ffmpeg)")
    a = ap.parse_args()

    w = Writer(a.out)
    build_sfx(w)
    build_footsteps(w)
    build_ambience(w)
    if not a.skip_music:
        build_music(w)

    total = sum(r[2] for r in w.report)
    print("%d file dibuat di %s (%.1f MB)" % (w.count, a.out, total / 1e6))
    for path, dur, size in sorted(w.report):
        print("  %-60s %6.2fs %7.1f KB" % (os.path.relpath(path, a.out), dur, size / 1024))


if __name__ == "__main__":
    main()
