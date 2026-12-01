"""Synthesise the game's sounds and ambient music (no samples, all generated).

    python audio_gen.py

Writes 22.05 kHz mono WAVs to Assets/Audio/:
  sfx_button, sfx_bubble, sfx_feed, sfx_eat, sfx_scatter, sfx_wipe, sfx_chime, sfx_sparkle,
  sfx_gift, sfx_coins, sfx_whoosh      and      music_ambient (48 s seamless loop:
  soft pad chords Cmaj9 - Am9 - Fmaj7#11 - G6/9, gentle kalimba plucks, the odd bubble)
"""
import math
import os
import wave

import numpy as np

SR = 22050
OUT = "Assets/Audio/"
os.makedirs(OUT, exist_ok=True)
rng = np.random.RandomState(7)


def t_(dur):
    return np.arange(int(SR * dur)) / SR


def env(n, a, d):
    """Attack (s) then exponential decay (time constant d, s)."""
    t = np.arange(n) / SR
    e = np.minimum(1.0, t / max(a, 1e-4)) * np.exp(-np.maximum(0, t - a) / max(d, 1e-4))
    return e


def lowpass(x, cutoff):
    """One-pole lowpass; cutoff may be an array (sweeps)."""
    c = np.broadcast_to(np.asarray(cutoff, float), x.shape)
    a = 1 - np.exp(-2 * math.pi * c / SR)
    y = np.zeros_like(x); acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc); y[i] = acc
    return y


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def sweep(f0, f1, dur, curve=1.0):
    t = t_(dur)
    f = f0 + (f1 - f0) * (t / dur) ** curve
    return np.sin(2 * math.pi * np.cumsum(f) / SR)


def bell(freq, dur, decay=0.6, amp=1.0):
    t = t_(dur)
    s = sum(a * np.sin(2 * math.pi * freq * r * t) * np.exp(-t / (decay * d))
            for r, a, d in ((1, 1.0, 1.0), (2.76, 0.35, 0.5), (5.4, 0.15, 0.25), (2.0, 0.2, 0.8)))
    return amp * s * np.minimum(1, t / 0.004)


def bloop(f0=260, f1=1000, dur=0.09, amp=1.0):
    s = sweep(f0, f1, dur, 0.6) * env(int(SR * dur), 0.004, dur * 0.45)
    return amp * s


def mix(total, parts):
    out = np.zeros(int(SR * total))
    for start, sig in parts:
        i = int(start * SR); j = min(len(out), i + len(sig))
        out[i:j] += sig[:j - i]
    return out


def save(name, x, peak=0.8):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(OUT + name + ".wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data.tobytes())
    print(name, f"{len(x) / SR:.2f}s")


def note(n):
    """MIDI note -> Hz."""
    return 440.0 * 2 ** ((n - 69) / 12)


# ------------------------------------------------------------------ effects
def effects():
    save("sfx_button", bell(1318, 0.12, 0.05) * 0.6 + np.concatenate([rng.randn(60) * 0.3, np.zeros(int(SR * 0.12) - 60)]), 0.5)
    save("sfx_bubble", mix(0.25, [(0, bloop(240, 980, 0.09)), (0.07, bloop(420, 1500, 0.06, 0.5))]), 0.6)
    n = int(SR * 0.3)
    splash = highpass(lowpass(rng.randn(n), 3000), 400) * env(n, 0.002, 0.06)
    save("sfx_feed", mix(0.35, [(0, splash * 0.8), (0.03, bloop(200, 700, 0.12))]), 0.6)
    # a crunchy CHOMP: a sharp bite click, a crunchy noise burst, then a low "omp" dropping in pitch
    n = int(SR * 0.16)
    click = highpass(rng.randn(int(SR * 0.012)), 3000) * np.linspace(1, 0, int(SR * 0.012))
    crunch = lowpass(highpass(rng.randn(int(SR * 0.05)), 900), 4500) * env(int(SR * 0.05), 0.001, 0.018)
    omp = sweep(230, 70, 0.16, 0.7) * env(n, 0.006, 0.05)
    save("sfx_eat", mix(0.2, [(0, click * 0.9), (0.004, crunch * 0.8), (0.01, omp)]), 0.7)
    n = int(SR * 0.45)
    cut = 300 + 2400 * np.sin(np.linspace(0, math.pi, n))
    save("sfx_scatter", lowpass(rng.randn(n), cut) * np.sin(np.linspace(0, math.pi, n)) ** 1.5, 0.5)
    n = int(SR * 0.22)
    sq = sweep(1500, 2300, 0.22) * env(n, 0.02, 0.1) * 0.3
    save("sfx_wipe", highpass(rng.randn(n), 2500) * np.sin(np.linspace(0, math.pi, n)) * 0.5 + sq, 0.4)
    save("sfx_chime", mix(1.6, [(0, bell(note(84), 1.3)), (0.09, bell(note(88), 1.2)), (0.18, bell(note(91), 1.4))]), 0.6)
    arp = [(i * 0.05, bell(note(n), 0.8, 0.3, 0.8 - i * 0.1)) for i, n in enumerate((91, 95, 98, 103))]
    shimmer = highpass(rng.randn(int(SR * 0.6)), 5000) * env(int(SR * 0.6), 0.05, 0.15) * 0.15
    save("sfx_sparkle", mix(1.0, arp + [(0, shimmer)]), 0.55)
    arp = [(0.12 + i * 0.07, bell(note(n), 1.2, 0.45)) for i, n in enumerate((72, 76, 79, 84, 88, 91, 96))]
    creak = lowpass(rng.randn(int(SR * 0.12)), 900) * env(int(SR * 0.12), 0.01, 0.05) * 0.5
    ticks = [(0.5 + rng.rand() * 0.6, bell(3000 + rng.rand() * 2500, 0.08, 0.03, 0.4)) for _ in range(10)]
    save("sfx_gift", mix(2.0, [(0, creak)] + arp + ticks), 0.65)
    save("sfx_coins", mix(0.8, [(i * 0.06 + rng.rand() * 0.03, bell(3200 + rng.rand() * 2400, 0.12, 0.04, 0.8 - i * 0.07)) for i in range(9)]), 0.5)
    n = int(SR * 1.4)
    rush = lowpass(rng.randn(n), 900 + 1800 * np.sin(np.linspace(0, math.pi, n))) * np.sin(np.linspace(0, math.pi, n)) * 0.6
    blips = [(rng.rand() * 1.2, bloop(200 + rng.rand() * 300, 700 + rng.rand() * 900, 0.07, 0.4 + rng.rand() * 0.4)) for _ in range(22)]
    save("sfx_whoosh", mix(1.5, [(0, rush)] + blips), 0.6)


# ------------------------------------------------------------------ ambient music
def music():
    L = 48.0
    chords = [[48, 55, 59, 62, 64], [45, 52, 55, 59, 60], [41, 48, 52, 57, 59], [43, 50, 52, 57, 59]]   # Cmaj9 Am9 Fmaj7#11 G6/9
    total = L + 4
    out = np.zeros(int(SR * total))
    seg = L / 8
    for k in range(8):
        ch = chords[k % 4]
        start = k * seg
        dur = seg + 2.5
        t = t_(dur)
        e = np.minimum(1, t / 1.6) * np.clip((dur - t) / 2.2, 0, 1)
        pad = np.zeros_like(t)
        for n in ch:
            f = note(n)
            for det in (-0.12, 0.0, 0.14):                     # a little chorus
                ph = rng.rand() * 6.28
                pad += np.sin(2 * math.pi * (f + det) * t + ph) + 0.25 * np.sin(2 * math.pi * 2 * (f + det) * t + ph)
        pad *= e * 0.05
        i = int(start * SR); out[i:i + len(pad)] += pad
        # kalimba plucks from the chord, an octave or two up, gently syncopated
        steps = rng.choice([0, 1], size=12, p=[0.45, 0.55])
        for s in range(12):
            if not steps[s]:
                continue
            n = ch[rng.randint(1, len(ch))] + 12 * rng.randint(1, 3)
            f = note(n)
            tt = t_(1.2)
            pl = (np.sin(2 * math.pi * f * tt) + 0.3 * np.sin(2 * math.pi * f * 4.02 * tt) * np.exp(-tt / 0.08)) * np.exp(-tt / 0.35)
            j = int((start + s * seg / 12) * SR); out[j:j + len(pl)] += pl * (0.05 + rng.rand() * 0.04)
    for _ in range(18):                                          # the odd bubble
        b = bloop(180 + rng.rand() * 200, 600 + rng.rand() * 700, 0.08, 0.06)
        j = int(rng.rand() * (L - 1) * SR); out[j:j + len(b)] += b
    out = lowpass(out, 3200)
    loop = out[:int(SR * L)].copy()
    tail = out[int(SR * L):]
    loop[:len(tail)] += tail                                     # wrap the ringing tail to the start: seamless
    save("music_ambient", loop, 0.7)


if __name__ == "__main__":
    effects()
    music()
