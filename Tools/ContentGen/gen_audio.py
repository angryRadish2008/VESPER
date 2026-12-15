#!/usr/bin/env python3
"""VESPER procedural audio generator.

Synthesizes the whole audio pack (music, ambient, SFX) with numpy only, writes temp
WAVs (stdlib `wave`) and encodes them to OGG Vorbis with ffmpeg into
Assets/Audio/Generated/{Music,Ambient,SFX}. Fully deterministic (fixed seeds).

Usage:
    python3 Tools/ContentGen/gen_audio.py            # generate everything
    python3 Tools/ContentGen/gen_audio.py --only rain # only files whose name contains 'rain'
    python3 Tools/ContentGen/gen_audio.py --check    # decode + verify loops, print table

Loop strategy:
  * Pads/drones/noise beds: render length L+F, then equal-power crossfade the last F
    seconds (the "tail") into the first F seconds. out[0] == x[L], so it continues
    seamlessly from out[L-1]; no fade in/out at the file ends.
  * Sparse events (bells, drums, piano, drips, thunder): placed with wrap-around into a
    buffer of exactly L and reverbed on a 3x tiled copy, so they are exactly periodic.
"""
import argparse
import os
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

import numpy as np

SR = 44100
SR_LOW = 11025            # pads are synthesized at 1/4 rate (they are lowpassed anyway)
UP = SR // SR_LOW
REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "Assets" / "Audio" / "Generated"
MUSIC_Q, AMB_Q, SFX_Q = 4, 4, 4

# ---------------------------------------------------------------- DSP helpers


def tvec(n, sr=SR):
    return np.arange(n) / sr


def midi(m):
    return 440.0 * 2.0 ** ((np.asarray(m, dtype=float) - 69) / 12)


def fft_filt(x, gain_fn, sr=SR):
    """Zero-phase frequency-domain filter."""
    n = len(x)
    f = np.fft.rfftfreq(n, 1 / sr)
    return np.fft.irfft(np.fft.rfft(x) * gain_fn(f), n)


def lowpass(x, fc, order=2, sr=SR):
    return fft_filt(x, lambda f: 1 / np.sqrt(1 + (f / fc) ** (2 * order)), sr)


def highpass(x, fc, order=2, sr=SR):
    return fft_filt(x, lambda f: 1 / np.sqrt(1 + (fc / np.maximum(f, 1e-9)) ** (2 * order)), sr)


def bn(rng, n, lo=None, hi=None, order=2, sr=SR):
    """Band-limited white noise normalised to unit std."""
    x = rng.standard_normal(n)
    if hi:
        x = lowpass(x, hi, order, sr)
    if lo:
        x = highpass(x, lo, order, sr)
    s = x.std()
    return x / (s if s > 0 else 1.0)


def slow_noise(rng, n, rate, sr=SR):
    """Smooth random modulator, unit std, bandwidth ~rate Hz."""
    x = lowpass(rng.standard_normal(n), rate, 2, sr)
    return x / x.std()


def comb(x, d, g):
    """Feedback comb y[n] = x[n] + g*y[n-d] (block-vectorised)."""
    y = x.copy()
    for i in range(d, len(y), d):
        j = min(i + d, len(y))
        y[i:j] += g * y[i - d:j - d]
    return y


def allpass(x, d, g):
    """Schroeder allpass y[n] = -g x[n] + x[n-d] + g y[n-d]."""
    y = np.empty_like(x)
    y[:d] = -g * x[:d]
    for i in range(d, len(x), d):
        j = min(i + d, len(x))
        y[i:j] = -g * x[i:j] + x[i - d:j - d] + g * y[i - d:j - d]
    return y


def reverb(x, rt60=2.5, wet=0.3, dry=1.0, offset=0, scale=1.0, damp=3500):
    """Schroeder reverb: 4 parallel feedback combs + 3 series allpasses + damping."""
    acc = np.zeros(len(x))
    for b in (1557, 1617, 1491, 1422):
        d = int(b * scale) + offset
        g = 10 ** (-3 * d / (rt60 * SR))
        acc += comb(x, d, g) * np.sqrt(1 - g * g)
    acc *= 0.5
    for d, g in ((556, 0.5), (441, 0.5), (341, 0.5)):
        acc = allpass(acc, int(d * scale) + offset // 4, g)
    acc = lowpass(acc, damp, 1)
    return dry * x + wet * acc


def preverb(x, **kw):
    """Reverb of a periodic signal: process 3 tiled copies, keep the middle one."""
    n = len(x)
    return reverb(np.tile(x, 3), **kw)[n:2 * n]


def upsample(x):
    """Ideal (FFT) 4x upsampling of a low-rate buffer."""
    n = len(x)
    X = np.fft.rfft(x)
    Y = np.zeros(n * UP // 2 + 1, dtype=complex)
    Y[:len(X)] = X
    return np.fft.irfft(Y, n * UP) * UP


def make_loop(x, L, F):
    """Crossfade tail x[L:L+F] into head x[:F]; returns length-L loopable signal."""
    p = np.linspace(0, 1, F, endpoint=False) * np.pi / 2
    out = x[:L].copy()
    out[:F] = x[:F] * np.sin(p) + x[L:L + F] * np.cos(p)
    return out


def normalize(x, peak_db):
    return x * (10 ** (peak_db / 20) / np.max(np.abs(x)))


def put(buf, sig, t0, gain=1.0, sr=SR):
    i = int(round(t0 * sr))
    if i >= len(buf) or i + len(sig) <= 0:
        return
    a, b = max(i, 0), min(len(buf), i + len(sig))
    buf[a:b] += gain * sig[a - i:b - i]


def put_wrap(buf, sig, t0, gain=1.0):
    n = len(buf)
    i = int(round(t0 * SR)) % n
    while len(sig) > 0:
        m = min(len(sig), n - i)
        buf[i:i + m] += gain * sig[:m]
        sig = sig[m:]
        i = 0


# ------------------------------------------------------------ voices / instruments

VOWELS = {  # (centre Hz, gain, bandwidth) -- kept dark on purpose
    "aah": [(650, 1.0, 130), (1100, 0.5, 160), (2400, 0.15, 250)],
    "ooh": [(330, 1.0, 80), (700, 0.3, 100), (2300, 0.04, 200)],
    "oh": [(430, 1.0, 100), (780, 0.55, 120), (2400, 0.08, 200)],
}


def harm_amps(f0, timbre, fmax=3800):
    K = max(1, int(fmax // f0))
    k = np.arange(1, K + 1)
    if timbre == "organ":
        w = [1, .6, .45, .3, .2, .12, .08, .05]
        a = np.zeros(K)
        a[:min(K, len(w))] = w[:K]
    else:  # formant-filtered sawtooth
        fk = k * f0
        a = 0.03 + sum(A * np.exp(-0.5 * ((fk - F) / B) ** 2) for F, A, B in VOWELS[timbre])
        a = a / k ** 0.6
    return k, a / np.sqrt(np.sum(a ** 2))


def add_voice(bufs, t0, dur, f0, timbre, amp, xf, rng, pan=0.5, vib=(5.0, 0.004)):
    """One sustained voice (organ or formant choir) at SR_LOW, raised-cosine in/out."""
    n = int(dur * SR_LOW)
    t = np.arange(n) / SR_LOW
    vr, vd = vib
    f = f0 * (1 + vd * np.sin(2 * np.pi * vr * t + rng.uniform(0, 6.28)) * np.minimum(1, t / 2.0))
    ph = 2 * np.pi * np.cumsum(f) / SR_LOW + rng.uniform(0, 6.28)
    k, a = harm_amps(f0, timbre)
    sig = np.zeros(n)
    for ki, ai in zip(k, a):
        sig += ai * np.sin(ki * ph)
    m = int(xf * SR_LOW)
    w = np.ones(n)
    r = 0.5 - 0.5 * np.cos(np.pi * np.arange(m) / m)
    w[:m] = r
    w[-m:] = np.minimum(w[-m:], r[::-1])
    sig *= w * amp
    put(bufs[0], sig, t0, 2 * (1 - pan), SR_LOW)
    put(bufs[1], sig, t0, 2 * pan, SR_LOW)


def pad_progression(bufs, total, chords, seg, xf, timbre, amp, rng, detune=7,
                    vib=(5.0, 0.004), timbre_hi=None, split=99):
    """Cycle `chords` every `seg` s with xf-second overlaps; each note = 2 detuned voices."""
    s, i = 0.0, 0
    while s < total:
        for ni, m in enumerate(chords[i % len(chords)]):
            tb = timbre_hi if (timbre_hi and ni >= split) else timbre
            for det, pan in ((-detune, 0.3), (detune, 0.7)):
                add_voice(bufs, s, seg + xf, float(midi(m)) * 2 ** (det / 1200), tb, amp, xf,
                          rng, pan, vib)
        s += seg
        i += 1


def drone_st(total, f0, harms, beat, lfo_rate, depth, rng):
    """Stereo drone at SR_LOW; R is slightly detuned from L (slow binaural beating)."""
    n = int(total * SR_LOW)
    t = np.arange(n) / SR_LOW
    outs = []
    for fo in (f0, f0 + beat):
        s = sum(a * np.sin(2 * np.pi * h * fo * t + rng.uniform(0, 6.28))
                for h, a in enumerate(harms, 1))
        lfo = 1 - depth + depth * (0.5 + 0.5 * np.sin(2 * np.pi * lfo_rate * t + rng.uniform(0, 6.28)))
        outs.append(s * lfo)
    return outs


def bell(f, dur, rng, amp=1.0):
    t = tvec(int(dur * SR))
    ratios = [0.5, 1, 1.19, 1.56, 2, 2.51, 3.0, 4.1]
    amps = [.6, 1, .6, .5, .4, .25, .2, .1]
    taus = [4, 3.4, 2.8, 2.2, 1.7, 1.2, .8, .5]
    s = sum(a * np.sin(2 * np.pi * r * f * t + rng.uniform(0, 6.28)) * np.exp(-t / tau)
            for r, a, tau in zip(ratios, amps, taus))
    s *= 1 - np.exp(-t / 0.003)
    return amp * lowpass(s, 3200) / 3


def musicbox(f, vel, rng, dur=4.0):
    t = tvec(int(dur * SR))
    cents = rng.uniform(-28, 28) - 12 * np.exp(-t / 0.6) + 8 * np.sin(2 * np.pi * 0.35 * t + rng.uniform(0, 6))
    ph = 2 * np.pi * np.cumsum(f * 2 ** (cents / 1200)) / SR
    s = np.zeros_like(t)
    for r, a, tau in ((1, 1, 1.6), (2.0, .4, .9), (4.1, .18, .45), (5.9, .06, .25)):
        s += a * np.sin(r * ph) * np.exp(-t / tau)
    s *= (1 - np.exp(-t / 0.002)) * vel
    return lowpass(s, 5000)


def piano(f, dur, vel, rng):
    t = tvec(int(dur * SR))
    s = np.zeros_like(t)
    for k in range(1, 11):
        fk = f * k * np.sqrt(1 + 0.0004 * k * k)
        if fk > 4500:
            break
        tau = 3.8 * (220 / max(f, 80)) ** 0.3 / (1 + 0.6 * (k - 1))
        a = 1 / k ** 1.2
        for c, g in ((1.0, 1.0), (1.0007, 0.6)):
            s += g * a * np.sin(2 * np.pi * fk * c * t + rng.uniform(0, 6.28)) * np.exp(-t / tau)
    s *= 1 - np.exp(-t / 0.004)
    s += 0.05 * bn(rng, len(t), None, 900) * np.exp(-t / 0.012)  # felt hammer
    return vel * lowpass(s, 4500) / 3


def drum(rng, vel):
    n = int(1.4 * SR)
    t = tvec(n)
    ph = 2 * np.pi * np.cumsum(40 + 45 * np.exp(-t / 0.05)) / SR
    body = np.sin(ph) * np.exp(-t / 0.25) * (1 - np.exp(-t / 0.004))
    skin = bn(rng, n, None, 220) * np.exp(-t / 0.04) * 0.25
    return vel * (body + skin)


def drip(rng, f0, amp):
    n = int(0.25 * SR)
    t = tvec(n)
    ph = 2 * np.pi * np.cumsum(f0 * (1 + 1.4 * (1 - np.exp(-t / 0.02)))) / SR
    return amp * np.sin(ph) * np.exp(-t / 0.03) * (1 - np.exp(-t / 0.001))


def echo(x, delay, g, taps):
    y = x.copy()
    d = int(delay * SR)
    for i in range(1, taps + 1):
        y[i * d:] += (g ** i) * x[:len(x) - i * d]
    return y


# ---------------------------------------------------------------- music pieces


def finish_music(padL, padR, evL, evR, L, F, ev_ratio, peak=-6.0):
    """pads: length L+F -> crossfaded loop; events: periodic length L; mix, normalise."""
    pads = [make_loop(highpass(lowpass(p, 6500), 28), L * SR, F * SR) for p in (padL, padR)]
    pk = max(np.max(np.abs(p)) for p in pads)
    ek = max(np.max(np.abs(e)) for e in (evL, evR)) if evL is not None else 1.0
    out = []
    for p, e in zip(pads, (evL, evR)):
        out.append(p + (e * ev_ratio * pk / ek if e is not None else 0))
    return normalize(np.stack(out), peak)


def stereo_pad_reverb(bufs, rt60, wet, dry=1.0):
    return [reverb(upsample(b), rt60, wet, dry, off) for b, off in zip(bufs, (0, 41))]


def music_menu(rng):
    L, F = 60, 4
    T = L + F
    n = T * SR_LOW
    bufs = [np.zeros(n), np.zeros(n)]
    chords = [[45, 52, 57, 60, 64], [41, 48, 53, 57, 60], [38, 45, 50, 53, 57], [40, 47, 52, 55, 59]]
    pad_progression(bufs, T, chords, 15, 6, "organ", 0.5, rng, 5, (4.5, 0.003),
                    timbre_hi="ooh", split=3)
    padL, padR = stereo_pad_reverb(bufs, 4.5, 0.5)
    evs = [np.zeros(L * SR), np.zeros(L * SR)]
    for t0, m, a in ((9, 64, 1.0), (31, 57, 0.8), (50, 69, 0.6)):  # sparse distant bell
        b = bell(float(midi(m)), 9, rng, a)
        put_wrap(evs[0], b, t0, 0.8)
        put_wrap(evs[1], b, t0, 1.0)
    evs = [preverb(e, rt60=5, wet=1.2, dry=0.4, offset=o, scale=1.3) for e, o in zip(evs, (0, 41))]
    return finish_music(padL, padR, evs[0], evs[1], L, F, 0.45)


def music_act1(rng):
    L, F = 60, 4
    T = L + F
    n = T * SR_LOW
    dL, dR = drone_st(T, 55.0, [1, .55, .35, .25, .12], 0.37, 0.06, 0.35, rng)
    rum = lowpass(rng.standard_normal(n), 90, 2, SR_LOW)
    rum *= 0.25 / rum.std()
    bufs = [dL * 0.9 + rum, dR * 0.9 + rum]
    choir = [np.zeros(n), np.zeros(n)]
    chords = [[57, 60, 64, 70], [53, 60, 65, 71], [50, 57, 62, 68], [52, 59, 65, 67], [57, 60, 63, 66]]
    pad_progression(choir, T, chords, 12, 5, "aah", 0.2, rng, 8, (4.8, 0.006))
    bufs = [b + c for b, c in zip(bufs, choir)]
    padL, padR = stereo_pad_reverb(bufs, 5.5, 0.6)
    return finish_music(padL, padR, None, None, L, F, 0)


def music_act2(rng):
    L, F = 60, 4
    T = L + F
    n = T * SR_LOW
    bufs = [np.zeros(n), np.zeros(n)]
    dL, dR = drone_st(T, 55.0, [1, .4, .15], 0.25, 0.05, 0.3, rng)
    for b, d in zip(bufs, (dL, dR)):
        b += 0.7 * d
    pad_progression(bufs, T, [[45, 52, 57], [41, 48, 53], [38, 45, 50], [40, 47, 52]], 15, 6,
                    "ooh", 0.12, rng, 9, (4.0, 0.004))
    padL, padR = stereo_pad_reverb(bufs, 3.5, 0.4)
    evs = [np.zeros(L * SR), np.zeros(L * SR)]
    scale = [64, 67, 69, 70, 72, 76, 79]  # includes Bb for unease
    t = 2.5
    while t < L - 3:
        idx = int(rng.integers(4, 7))
        for _ in range(int(rng.integers(3, 6))):
            note = musicbox(float(midi(scale[idx])), rng.uniform(0.5, 1.0), rng)
            pan = rng.uniform(0.3, 0.7)
            put_wrap(evs[0], note, t, 2 * (1 - pan))
            put_wrap(evs[1], note, t + 0.012, 2 * pan)
            # second, flatter detuned tine layer -> fragile chorus
            put_wrap(evs[0], note, t + 0.02, 0.25)
            idx = int(np.clip(idx + rng.choice([-1, -1, -2, 1]), 0, len(scale) - 1))
            t += float(rng.choice([0.7, 0.9, 1.1, 1.6, 0.8])) + rng.uniform(-0.1, 0.1)
        t += rng.uniform(5, 8)
    evs = [preverb(e, rt60=2.8, wet=0.4, offset=o) for e, o in zip(evs, (0, 41))]
    return finish_music(padL, padR, evs[0], evs[1], L, F, 0.9)


def music_act3(rng):
    L, F = 60, 4
    T = L + F
    n = T * SR_LOW
    dL, dR = drone_st(T, 36.7, [1, .8, .6, .35, .2, .1], 0.2, 0.04, 0.3, rng)
    bufs = [dL * 0.9, dR * 0.9]
    chant = [np.zeros(n), np.zeros(n)]
    pad_progression(chant, T, [[50, 57, 62], [50, 56, 62], [48, 55, 62], [50, 57, 65]], 15, 6,
                    "oh", 0.25, rng, 10, (3.5, 0.005))
    # chanting phrase rhythm: slow syllable-like swells (period 2.4 s)
    mod = 0.5 + 0.5 * np.sin(np.pi * np.arange(n) / SR_LOW / 2.4) ** 2
    bufs = [b + c * mod for b, c in zip(bufs, chant)]
    padL, padR = stereo_pad_reverb(bufs, 5.0, 0.55)
    evs = [np.zeros(L * SR), np.zeros(L * SR)]
    for k in range(50):  # 50 BPM -> 1.2 s per beat, exactly 50 beats in 60 s
        vel = (1.0, 0.5, 0.75, 0.5)[k % 4]
        h = drum(rng, vel)
        put_wrap(evs[0], h, k * 1.2, 1.0)
        put_wrap(evs[1], h, k * 1.2, 1.0)
    evs = [preverb(e, rt60=2.5, wet=0.5, offset=o, scale=1.2) for e, o in zip(evs, (0, 41))]
    return finish_music(padL, padR, evs[0], evs[1], L, F, 0.9)


def music_ending(rng):
    L, F = 60, 4
    T = L + F
    n = T * SR_LOW
    bufs = [np.zeros(n), np.zeros(n)]
    pad_progression(bufs, T, [[57, 60, 64], [53, 57, 60], [55, 60, 64], [55, 59, 62]], 15, 6,
                    "ooh", 0.2, rng, 6, (4.2, 0.004))
    padL, padR = stereo_pad_reverb(bufs, 4.0, 0.5)
    evs = [np.zeros(L * SR), np.zeros(L * SR)]
    notes = [(0.5, 45, .7), (15.5, 41, .7), (30.5, 48, .6), (45.5, 43, .6),   # bass
             (3, 76, .55), (7.5, 72, .5), (11, 69, .5),                        # Am
             (17.5, 72, .5), (21, 69, .45), (25.5, 65, .55),                   # F
             (31.5, 67, .5), (35, 72, .45), (40, 76, .45),                     # C
             (47, 74, .5), (51, 71, .45), (56, 67, .5)]                        # G
    for t0, m, v in notes:
        p = piano(float(midi(m)), 7.0, v, rng)
        pan = 0.3 + 0.4 * (m - 40) / 40
        put_wrap(evs[0], p, t0 + rng.uniform(-0.15, 0.15), 2 * (1 - pan))
        put_wrap(evs[1], p, t0 + rng.uniform(-0.15, 0.15), 2 * pan)
    evs = [preverb(e, rt60=3.2, wet=0.35, offset=o) for e, o in zip(evs, (0, 41))]
    return finish_music(padL, padR, evs[0], evs[1], L, F, 1.0)


# ---------------------------------------------------------------- ambient (mono)


def amb_finish(x, L, F):
    return normalize(make_loop(highpass(x, 25), L * SR, F * SR), -6.0)


def amb_rain(rng):
    L, F = 40, 3
    n = (L + F) * SR
    body = bn(rng, n, 500, 2500) + 0.6 * bn(rng, n, 2500, 6000)
    body *= 1 + 0.1 * slow_noise(rng, n, 0.3)
    body /= body.std()
    ticks = np.zeros(n)
    kern = []
    for _ in range(8):  # droplet tick variants
        t = tvec(int(0.02 * SR))
        kern.append(np.sin(2 * np.pi * rng.uniform(1500, 4200) * t) * np.exp(-t / 0.003))
    for tt in np.sort(rng.uniform(0, L + F - 0.05, int(40 * (L + F)))):
        put(ticks, kern[int(rng.integers(8))], tt, rng.uniform(0.15, 0.6))
    x = body + 0.7 * ticks
    x = lowpass(x, 7000)
    x /= x.std()
    y = amb_finish(x, L, F)
    # very soft low thunder, wrapped so the loop stays seamless
    th = np.zeros(L * SR)
    for t0, a in ((8, 0.45), (27, 0.3)):
        m = 10 * SR
        t = tvec(m)
        env = (1 - np.exp(-t / 1.2)) * np.exp(-t / 2.8) * (0.7 + 0.3 * np.sin(2 * np.pi * 0.7 * t))
        r = bn(rng, m, None, 110) * env
        put_wrap(th, r, t0, a)
    y = y / y.std() + th
    return normalize(y, -6.0)


def amb_wind(rng):
    L, F = 40, 3
    n = (L + F) * SR
    gust = np.clip(0.5 + 0.35 * slow_noise(rng, n, 0.07), 0.05, None)
    x = bn(rng, n, 60, 400) * 0.5 * gust ** 1.5
    for c, rate in ((220, .11), (330, .13), (480, .09), (700, .12), (1000, .10)):
        band = bn(rng, n, c * 0.94, c * 1.06, 3)  # narrow "resonance" that fades in/out
        mod = np.clip(0.5 + 0.5 * slow_noise(rng, n, rate), 0, None) ** 2
        x += 0.7 * band * mod * gust
    x = lowpass(x, 3000)
    return amb_finish(x, L, F)


def amb_choir(rng):
    L, F = 40, 3
    T = L + F
    n = T * SR_LOW
    bufs = [np.zeros(n), np.zeros(n)]
    pad_progression(bufs, T, [[50, 57, 62, 65], [46, 53, 58, 65], [48, 55, 60, 64], [45, 52, 57, 64]],
                    10, 4, "ooh", 0.2, rng, 12, (4.0, 0.006), timbre_hi="aah", split=2)
    x = bufs[0] + bufs[1]
    # murmured syllables: ~3.5 Hz random amplitude modulation
    m = 1 / (1 + np.exp(-1.5 * slow_noise(rng, n, 3.5, SR_LOW)))
    x = x * (0.35 + 0.65 * m)
    x = lowpass(x, 700, 3, SR_LOW)
    x = upsample(x)
    x = reverb(x, 6.0, 1.0, 0.3, 0, 1.4, 2000)
    return amb_finish(lowpass(x, 900, 2), L, F)


def amb_dungeon(rng):
    L, F = 40, 3
    n = (L + F) * SR
    t = tvec(n)
    hum = sum(a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28))
              for f, a in ((50, 1), (50.6, .8), (100.3, .35), (150.2, .15), (75, .2)))
    hum *= 0.8 + 0.2 * np.sin(2 * np.pi * 0.08 * t)
    hum /= hum.std()
    rum = bn(rng, n, None, 140) * (0.6 + 0.2 * slow_noise(rng, n, 0.1))
    x = lowpass(hum * 0.8 + rum * 0.6, 1500)
    x /= x.std()
    y = amb_finish(x, L, F)
    d = np.zeros(L * SR)
    for t0 in (3.1, 8.7, 13.0, 19.6, 24.2, 29.9, 35.3):  # irregular drips (+ jitter)
        put_wrap(d, drip(rng, rng.uniform(700, 1400), rng.uniform(0.35, 0.7)), t0 + rng.uniform(-.4, .4))
    d = echo(d, 0.41, 0.4, 3)
    d = preverb(lowpass(d, 3500), rt60=3.5, wet=1.0, dry=0.5, scale=1.5)
    y = y / y.std() * 0.5 + d
    return normalize(y, -6.0)


# ------------------------------------------------------------------------ SFX


def thump(dur, f0, f1, tf, ta, amp=1.0, atk=0.002):
    t = tvec(int(dur * SR))
    ph = 2 * np.pi * np.cumsum(f1 + (f0 - f1) * np.exp(-t / tf)) / SR
    return amp * np.sin(ph) * np.exp(-t / ta) * (1 - np.exp(-t / atk))


def nburst(rng, dur, lo, hi, tau, amp, atk=0.0008):
    n = int(dur * SR)
    t = tvec(n)
    return amp * bn(rng, n, lo, hi) * np.exp(-t / tau) * (1 - np.exp(-t / atk))


def partials(rng, freqs, amps, taus, dur, atk=0.001):
    t = tvec(int(dur * SR))
    s = sum(a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-t / tau)
            for f, a, tau in zip(freqs, amps, taus))
    return s * (1 - np.exp(-t / atk))


def sfx_finish(x, length, peak_db=-3.0, fade=0.01):
    n = int(length * SR)
    y = np.zeros(n)
    m = min(n, len(x))
    y[:m] = x[:m]
    f = int(fade * SR)
    y[-f:] *= 0.5 + 0.5 * np.cos(np.pi * np.arange(f) / f)
    return normalize(y, peak_db)


def sfx_step_walk(rng):
    buf = np.zeros(int(0.15 * SR))
    put(buf, thump(0.15, rng.uniform(95, 130), rng.uniform(50, 65), 0.025, rng.uniform(.04, .06)), 0, 1.0)
    put(buf, nburst(rng, 0.12, rng.uniform(250, 500), rng.uniform(1800, 3000), rng.uniform(.02, .035), .35), 0)
    put(buf, nburst(rng, 0.08, 500, 2500, .02, .15), rng.uniform(.04, .06))  # scuff
    return sfx_finish(buf, 0.15, -3.0, 0.03)


def sfx_step_crouch(rng):
    buf = np.zeros(int(0.12 * SR))
    put(buf, thump(0.12, rng.uniform(75, 95), 52, 0.03, .04, 0.6), 0)
    put(buf, nburst(rng, 0.1, None, rng.uniform(700, 1000), rng.uniform(.025, .04), .3), 0)
    return sfx_finish(lowpass(buf, 1200), 0.12, -9.0, 0.03)  # quieter than walk


def sfx_spotted(rng):
    n = int(0.8 * SR)
    t = tvec(n)
    x = np.zeros(n)
    for f in (440.0, 466.2, 622.3, 932.3):  # minor-second + tritone cluster
        bend = 1 + 0.02 * (1 - np.exp(-t / 0.2))
        vib = 1 + 0.008 * np.sin(2 * np.pi * rng.uniform(5.5, 6.5) * t)
        ph = 2 * np.pi * np.cumsum(f * bend * vib) / SR
        x += sum(np.sin(k * ph + rng.uniform(0, 6.28)) / k for k in range(1, 9))
    x *= (1 - np.exp(-t / 0.012)) * np.exp(-t / 0.4)
    x += 0.5 * bn(rng, n, 2000, 4500) * np.exp(-t / 0.08) * 0.1
    return sfx_finish(lowpass(x, 5000), 0.8, -3.0, 0.08)


def sfx_alarm(rng):
    n = int(1.5 * SR)
    t = tvec(n)
    b = partials(rng, [280 * r for r in (.5, 1, 1.2, 1.5, 2, 2.5, 3, 4.2)],
                 [.6, 1, .7, .6, .5, .3, .25, .15], [1.2, 1.0, .8, .6, .5, .35, .25, .15], 1.5, 0.002)
    put(b, nburst(rng, 0.05, 800, 4000, .01, .6), 0)
    sw = np.zeros(n)
    for f in (311.1, 329.6, 466.2):
        ph = 2 * np.pi * np.cumsum(f * (1 + 0.004 * np.sin(2 * np.pi * 5 * t))) / SR
        sw += sum(np.sin(k * ph) / k for k in range(1, 7))
    sw *= np.sin(np.pi * t / 1.5) ** 2 * 0.3
    return sfx_finish(lowpass(b * 0.6 + sw, 6000), 1.5, -3.0, 0.08)


def sfx_punch(rng):
    buf = np.zeros(int(0.3 * SR))
    put(buf, thump(0.3, 140, 48, .04, .09, 1.0), 0)
    put(buf, nburst(rng, 0.2, None, 700, .03, .35), 0)
    put(buf, nburst(rng, 0.25, None, 300, .1, .2), 0)
    return sfx_finish(buf, 0.3, -3.0, 0.04)


def sfx_enemy_attack(rng):
    buf = np.zeros(int(0.5 * SR))
    t = tvec(int(0.3 * SR))
    for lo, hi, tp, a in ((200, 600, .14, .25), (600, 1800, .17, .3), (1500, 3500, .2, .2)):
        env = (t / tp) * np.exp(1 - t / tp)
        put(buf, bn(rng, len(t), lo, hi) * env * a, 0)
    put(buf, thump(0.3, 120, 40, .03, .12, 1.0), 0.27)
    put(buf, nburst(rng, 0.2, None, 800, .04, .4), 0.27)
    return sfx_finish(buf, 0.5, -3.0, 0.05)


def sfx_enemy_death(rng):
    buf = np.zeros(int(0.8 * SR))
    put(buf, thump(0.5, 90, 45, .05, .15, 1.0), 0.03)
    put(buf, nburst(rng, 0.3, None, 600, .06, .4), 0.03)
    put(buf, partials(rng, [640, 1380], [.08, .04], [.08, .05], 0.3), 0.03)  # stone ring
    put(buf, thump(0.3, 80, 48, .04, .08, 0.35), 0.3)                        # bounce
    r = np.zeros(int(0.3 * SR))
    put(r, nburst(rng, 0.3, 200, 1500, .12, 1.0, 0.05), 0)                   # cloth drag
    put(buf, r, 0.45, 0.1)
    buf = reverb(buf, 0.5, 0.2, 1.0, 0, 0.5, 3000)
    return sfx_finish(buf, 0.8, -3.0, 0.08)


def sfx_player_death(rng):
    buf = np.zeros(int(2.5 * SR))
    put(buf, thump(1.4, 70, 28, .15, .8, 1.0, 0.005), 0)
    put(buf, nburst(rng, 1.0, None, 200, .4, .35, 0.01), 0)
    for t0, a in ((0.65, .8), (1.4, .55), (2.2, .3)):  # slowing, fading heartbeat (lub-dub)
        put(buf, thump(0.3, 60, 45, .02, .07, a), t0)
        put(buf, thump(0.3, 55, 42, .02, .07, a * .65), t0 + 0.2)
    return sfx_finish(lowpass(buf, 400, 2), 2.5, -3.0, 0.12)


def sfx_lever(rng):
    buf = np.zeros(int(0.6 * SR))
    metal = [190, 470, 860, 1330, 1890]
    put(buf, nburst(rng, 0.05, 800, 4000, .01, .5), 0)
    put(buf, partials(rng, metal, [1, .7, .5, .3, .2], [.12, .09, .07, .05, .04], 0.3), 0, 0.4)
    put(buf, thump(0.2, 100, 60, .03, .06, 0.6), 0)
    for t0 in (0.08, 0.14, 0.2, 0.26, 0.31):  # ratchet mechanism
        put(buf, nburst(rng, 0.03, 1500, 5000, .004, .3), t0)
        put(buf, partials(rng, [1100], [.15], [.01], 0.03), t0)
    put(buf, thump(0.3, 85, 45, .04, .1, 1.0), 0.38)
    put(buf, partials(rng, [150, 380, 720, 1150], [1, .6, .4, .25], [.2, .15, .1, .07], 0.3), 0.38, 0.45)
    put(buf, nburst(rng, 0.05, 600, 3500, .01, .5), 0.38)
    return sfx_finish(lowpass(buf, 6000), 0.6, -3.0, 0.04)


def sfx_door_open(rng):
    n = int(1.15 * SR)
    t = tvec(n)
    f = 150 + 110 * (t / 1.1) ** 1.5 + 12 * slow_noise(rng, n, 12)
    ph = 2 * np.pi * np.cumsum(f) / SR
    saw = sum(np.sin(k * ph) / k for k in range(1, 21))
    creak = bandpass_mix(saw)
    am = np.clip(0.55 + 0.8 * slow_noise(rng, n, 18), 0, 1)  # stick-slip
    env = np.minimum(t / 0.1, 1) * np.minimum((1.15 - t) / 0.15, 1)
    buf = np.zeros(int(1.5 * SR))
    put(buf, creak * am * env * 0.7, 0)
    put(buf, nburst(rng, 0.05, 1200, 5000, .005, .8), 1.18)  # latch
    put(buf, partials(rng, [820, 1650], [.3, .15], [.03, .02], 0.1), 1.18)
    put(buf, thump(0.2, 120, 70, .03, .08, 0.8), 1.25)       # door settles
    put(buf, nburst(rng, 0.1, None, 1000, .04, .3), 1.25)
    return sfx_finish(lowpass(buf, 5000), 1.5, -3.0, 0.05)


def bandpass_mix(x):
    """Cheap wooden-resonance colouring: two formant-ish bands + low-passed body."""
    hp = lambda a, lo, hi: highpass(lowpass(a, hi), lo)
    return hp(x, 400, 700) + 0.7 * hp(x, 900, 1600) + 0.3 * lowpass(x, 1500)


def sfx_key_pickup(rng):
    buf = np.zeros(int(0.5 * SR))
    for t0, f, a in ((0, 1900, .8), (.055, 2230, .7), (.12, 2850, .6), (.19, 2530, .5)):
        put(buf, partials(rng, [f, f * 2.76], [1, .4], [.12, .06], 0.4), t0, a)
        put(buf, nburst(rng, 0.02, 2500, 6000, .003, .3), t0, a)
    return sfx_finish(lowpass(buf, 6000), 0.5, -3.0, 0.03)


def sfx_paper(rng):
    n = int(0.6 * SR)
    t = tvec(n)
    imp = np.zeros(n)
    idx = rng.random(n) < 70 / SR
    imp[idx] = rng.lognormal(0, 0.6, idx.sum())
    k = np.exp(-tvec(int(0.025 * SR)) / 0.004)
    env = 0.2 + np.convolve(imp, k)[:n]
    x = bn(rng, n, 1200, 5500) * env
    x *= np.minimum(t / 0.05, 1) * (1 - t / 0.6) ** 0.7
    return sfx_finish(x, 0.6, -3.0, 0.05)


def sfx_battery(rng):
    buf = np.zeros(int(0.3 * SR))

    def click(fs, a):
        c = partials(rng, [900 * fs, 1450 * fs, 2300 * fs], [a, .6 * a, .3 * a], [.03, .02, .012], 0.1)
        put(c, nburst(rng, 0.04, 1500, 5000, .004, .5 * a), 0)
        return c
    put(buf, click(1.0, 0.8), 0)
    put(buf, click(0.8, 1.0), 0.13)
    put(buf, click(0.9, 0.2), 0.17)
    return sfx_finish(lowpass(buf, 5500), 0.3, -3.0, 0.03)


def sfx_flashlight(rng):
    buf = np.zeros(int(0.1 * SR))
    put(buf, nburst(rng, 0.02, 2000, 6000, .002, .8), 0)
    put(buf, partials(rng, [1800, 1100], [.4, .4], [.01, .015], 0.05), 0)
    put(buf, nburst(rng, 0.02, 1500, 5000, .002, .35), 0.045)
    put(buf, partials(rng, [1400], [.2], [.008], 0.03), 0.045)
    return sfx_finish(lowpass(buf, 6000), 0.1, -3.0, 0.02)


# --------------------------------------------------------------------- driver

JOBS = []  # (relative path, function, channels-seed, quality)
for i, name in enumerate(("menu", "act1", "act2", "act3", "ending")):
    JOBS.append((f"Music/music_{name}.ogg", globals()[f"music_{name}"], 100 + i, MUSIC_Q))
for i, name in enumerate(("rain", "wind", "choir", "dungeon")):
    JOBS.append((f"Ambient/amb_{name}.ogg", globals()[f"amb_{name}"], 200 + i, AMB_Q))
for i in range(4):
    JOBS.append((f"SFX/step_walk_{i + 1}.ogg", sfx_step_walk, 300 + i, SFX_Q))
for i in range(3):
    JOBS.append((f"SFX/step_crouch_{i + 1}.ogg", sfx_step_crouch, 310 + i, SFX_Q))
for i, name in enumerate(("spotted", "alarm", "punch", "enemy_attack", "enemy_death", "player_death",
                          "lever", "door_open", "key_pickup", "paper", "battery", "flashlight_click")):
    fn = {"flashlight_click": sfx_flashlight}.get(name) or globals()[f"sfx_{name}"]
    JOBS.append((f"SFX/{name}.ogg", fn, 400 + i, SFX_Q))
LOOPS = {j[0] for j in JOBS if j[0].startswith(("Music/", "Ambient/"))}


def write_wav(path, x):
    a = np.atleast_2d(x)
    data = (np.clip(a, -1, 1) * 32767).astype("<i2").T.copy()
    with wave.open(str(path), "wb") as w:
        w.setnchannels(a.shape[0])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


def generate(only=None):
    with tempfile.TemporaryDirectory() as tmp:
        for rel, fn, seed, q in JOBS:
            if only and only not in rel:
                continue
            x = fn(np.random.default_rng(seed))
            wav = Path(tmp) / "t.wav"
            write_wav(wav, x)
            dst = OUT / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            # bitexact flags keep the Ogg serial number fixed => byte-identical reruns
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav),
                            "-fflags", "+bitexact", "-flags:a", "+bitexact",
                            "-c:a", "libvorbis", "-q:a", str(q), str(dst)], check=True)
            print(f"wrote {rel}  ({dst.stat().st_size / 1024:.0f} KiB)", flush=True)


def read_wav(path):
    with wave.open(str(path), "rb") as w:
        ch, n = w.getnchannels(), w.getnframes()
        d = np.frombuffer(w.readframes(n), dtype="<i2").reshape(-1, ch) / 32768.0
    return d


def check():
    total, bad = 0, False
    print(f"{'file':34}{'dur(s)':>8}{'ch':>4}{'peak dBFS':>11}{'size KiB':>10}")
    loops = []
    with tempfile.TemporaryDirectory() as tmp:
        for rel, *_ in JOBS:
            p = OUT / rel
            if not p.exists():
                print(f"{rel:34} MISSING")
                bad = True
                continue
            wav = Path(tmp) / "d.wav"
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(p), str(wav)], check=True)
            d = read_wav(wav)
            pk = 20 * np.log10(np.abs(d).max() + 1e-12)
            sz = p.stat().st_size
            total += sz
            print(f"{rel:34}{len(d) / SR:8.2f}{d.shape[1]:4d}{pk:11.2f}{sz / 1024:10.0f}")
            if rel in LOOPS:
                loops.append((rel, d))
    print(f"\nTotal size: {total / 1e6:.2f} MB ({'OK' if total < 12e6 else 'TOO BIG'})")
    print("\nLoop checks: |last-first| per channel (vs typical sample step), RMS dBFS first/last 0.25 s")
    h = int(0.25 * SR)
    for rel, d in loops:
        step = np.sqrt(np.mean(np.diff(d, axis=0) ** 2))
        jump = np.abs(d[-1] - d[0]).max()
        rf = 20 * np.log10(np.sqrt(np.mean(d[:h] ** 2)) + 1e-12)
        rl = 20 * np.log10(np.sqrt(np.mean(d[-h:] ** 2)) + 1e-12)
        flag = "" if (jump < 0.02 and abs(rf - rl) < 3) else "  <-- CHECK"
        print(f"{rel:34} jump={jump:.4f} rms-step={step:.4f}  first={rf:6.1f}  last={rl:6.1f}{flag}")
    return 0 if not bad else 1


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", help="substring filter on output path")
    ap.add_argument("--check", action="store_true", help="verify existing files and print table")
    a = ap.parse_args()
    sys.exit(check() if a.check else (generate(a.only) or 0))
