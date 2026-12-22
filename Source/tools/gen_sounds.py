"""Placeholder sounds. Run from anywhere; writes into the mod's Sounds/ folder.

HP/EffigyWail.wav: the wailing effigy's scream. HP/RiteStart.wav and HP/SoulRelease.wav: the altar and press. HP/Piccolo.wav, Violin.wav, Guitar.wav, Drums.wav, Tuba.wav, Trombone.wav: the sonic instruments' shots; TromboneKill.wav: the sad trombone a trombone kill plays. HP/Peebo.wav, BladeFall.wav, TrapDoor.wav, ArchonArrives.wav: Peebo's chirp, the guillotine, the gallows and a ruler at the sphere gate. A falling, wavering voice-like tone with breath noise.
Replace with a real recording when there is one.
"""
import math
import os
import random
import struct
import wave

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RATE = 22050


def wail(seconds=2.6):
    random.seed(7)
    n = int(RATE * seconds)
    out = []
    phase = [0.0, 0.0, 0.0]
    noise = 0.0
    for k in range(n):
        t = k / RATE
        env = min(1.0, t / 0.25) * min(1.0, (seconds - t) / 0.9)
        f = 620 - 260 * (t / seconds) + 18 * math.sin(2 * math.pi * 5.5 * t)
        s = 0.0
        for j, (mult, amp) in enumerate([(1.0, 0.6), (2.01, 0.25), (3.02, 0.12)]):
            phase[j] += 2 * math.pi * f * mult / RATE
            s += amp * math.sin(phase[j])
        noise = 0.85 * noise + 0.15 * random.uniform(-1, 1)
        out.append(env * (0.8 * s + 0.35 * noise))
    peak = max(abs(v) for v in out)
    return [v / peak * 0.85 for v in out]


def drone(seconds=2.2):
    """RiteStart: a low, beating drone that swells in: the rite beginning."""
    n = int(RATE * seconds)
    out = []
    for k in range(n):
        t = k / RATE
        env = min(1.0, t / 0.8) * min(1.0, (seconds - t) / 0.6)
        s = 0.5 * math.sin(2 * math.pi * 82 * t) + 0.35 * math.sin(2 * math.pi * 85.5 * t) + 0.15 * math.sin(2 * math.pi * 164 * t)
        out.append(env * s)
    peak = max(abs(v) for v in out)
    return [v / peak * 0.8 for v in out]


def release(seconds=1.6):
    """SoulRelease: a rising, glassy tone with a breathy tail: the soul coming free."""
    random.seed(11)
    n = int(RATE * seconds)
    out, phase, noise = [], 0.0, 0.0
    for k in range(n):
        t = k / RATE
        env = min(1.0, t / 0.05) * math.exp(-2.2 * t)
        f = 300 + 900 * (t / seconds) ** 0.6
        phase += 2 * math.pi * f / RATE
        noise = 0.9 * noise + 0.1 * random.uniform(-1, 1)
        out.append(env * (0.7 * math.sin(phase) + 0.2 * math.sin(2.003 * phase) + 0.4 * noise))
    peak = max(abs(v) for v in out)
    return [v / peak * 0.85 for v in out]


def piccolo(seconds=0.45):
    """Piccolo: a shrill, breathy note that bends up into pitch and rings off: the resonant piccolo's shot."""
    random.seed(23)
    n = int(RATE * seconds)
    out, phase, noise = [], 0.0, 0.0
    for k in range(n):
        t = k / RATE
        env = min(1.0, t / 0.015) * math.exp(-3.5 * max(0.0, t - 0.08))
        f = 2093 * (1 - 0.04 * math.exp(-t / 0.03)) * (1 + 0.006 * math.sin(2 * math.pi * 6.5 * t))
        phase += 2 * math.pi * f / RATE
        noise = 0.6 * noise + 0.4 * random.uniform(-1, 1)
        breath = 0.25 * math.exp(-t / 0.05) + 0.06
        out.append(env * (0.75 * math.sin(phase) + 0.12 * math.sin(2 * phase) + 0.08 * math.sin(3 * phase) + breath * noise))
    peak = max(abs(v) for v in out)
    return [v / peak * 0.8 for v in out]


def bowed(seconds=0.6):
    """Violin: a bowed note, sawtooth-ish with bow noise and a nervous vibrato."""
    random.seed(29)
    n = int(RATE * seconds)
    out, phase, noise = [], 0.0, 0.0
    for k in range(n):
        t = k / RATE
        env = min(1.0, t / 0.06) * min(1.0, (seconds - t) / 0.2)
        f = 659 * (1 + 0.012 * math.sin(2 * math.pi * 7 * t))
        phase += 2 * math.pi * f / RATE
        saw = sum(math.sin(h * phase) / h for h in range(1, 9))
        noise = 0.5 * noise + 0.5 * random.uniform(-1, 1)
        out.append(env * (0.6 * saw + 0.12 * noise))
    peak = max(abs(v) for v in out)
    return [v / peak * 0.8 for v in out]


def plucked(seconds=0.9):
    """Guitar: a Karplus-Strong power chord (root and fifth), slightly overdriven."""
    random.seed(31)
    n = int(RATE * seconds)
    out = [0.0] * n
    for f in (110.0, 165.0, 220.0):
        period = int(RATE / f)
        buf = [random.uniform(-1, 1) for _ in range(period)]
        for k in range(n):
            v = buf[k % period]
            buf[k % period] = 0.996 * 0.5 * (v + buf[(k + 1) % period])
            out[k] += v
    out = [math.tanh(1.8 * v) for v in out]
    peak = max(abs(v) for v in out)
    return [v / peak * 0.8 for v in out]


def drum(seconds=0.7):
    """War drum: a deep pitched thump with a skin slap."""
    random.seed(37)
    n = int(RATE * seconds)
    out, phase = [], 0.0
    for k in range(n):
        t = k / RATE
        f = 55 + 70 * math.exp(-t / 0.04)
        phase += 2 * math.pi * f / RATE
        body = math.sin(phase) * math.exp(-t / 0.22)
        slap = random.uniform(-1, 1) * math.exp(-t / 0.015) * 0.5
        out.append(body + slap)
    peak = max(abs(v) for v in out)
    return [v / peak * 0.85 for v in out]


def brass(seconds=1.0):
    """Tuba: a low, buzzing brass note that swells, with a sub-bass undertone."""
    n = int(RATE * seconds)
    out, phase = [], 0.0
    for k in range(n):
        t = k / RATE
        env = min(1.0, t / 0.12) * min(1.0, (seconds - t) / 0.25)
        f = 58 * (1 + 0.03 * math.exp(-t / 0.05))
        phase += 2 * math.pi * f / RATE
        s = sum(math.sin(h * phase) * (0.9 ** h) for h in range(1, 12))
        sub = 0.6 * math.sin(0.5 * phase)
        out.append(env * math.tanh(0.8 * (s + sub)))
    peak = max(abs(v) for v in out)
    return [v / peak * 0.85 for v in out]


def _trombone_tone(f0, f1, seconds, vib=0.0, wah=True):
    """One trombone note: buzzy brass sliding from f0 to f1, through a plunger-mute 'wah'."""
    n = int(RATE * seconds)
    out, phase = [], 0.0
    for k in range(n):
        t = k / RATE
        f = f0 + (f1 - f0) * min(1.0, t / (seconds * 0.6))
        f *= 1 + vib * math.sin(2 * math.pi * 5.5 * t) * min(1.0, t / 0.3)
        phase += 2 * math.pi * f / RATE
        bright = 0.35 + 0.65 * (min(1.0, t / 0.12) if wah else 1.0)
        s = sum(math.sin(h * phase) * (bright ** (h - 1)) / h for h in range(1, 14))
        env = min(1.0, t / 0.03) * min(1.0, (seconds - t) / 0.08)
        out.append(env * math.tanh(1.4 * s))
    return out


def trombone_shot():
    """Trombone: a fat slide up into the note."""
    out = _trombone_tone(155, 233, 0.75)
    peak = max(abs(v) for v in out)
    return [v / peak * 0.85 for v in out]


def sad_trombone():
    """The kill: wah, wah, wah, wahhhh (Bb, A, Ab, G, the last one long with a wobble)."""
    out = []
    for f, d, vib in ((233.1, 0.42, 0), (220.0, 0.42, 0), (207.7, 0.42, 0), (196.0, 1.3, 0.025)):
        out += _trombone_tone(f * 1.01, f, d, vib)
        out += [0.0] * int(RATE * 0.05)
    peak = max(abs(v) for v in out)
    return [v / peak * 0.85 for v in out]


def peebo(seconds=0.4):
    """Peebo: two small rising squeaks."""
    out, phase = [], 0.0
    for i in range(int(RATE * seconds)):
        t = i / RATE
        u = (t % 0.2) / 0.2
        phase += 2 * math.pi * (700 + 650 * u + (250 if t >= 0.2 else 0)) / RATE
        out.append(0.45 * math.sin(math.pi * u) ** 0.7 * (math.sin(phase) + 0.25 * math.sin(2 * phase)))
    return out


def blade_fall(seconds=1.0):
    """The guillotine: a rasping slide, a heavy thud, a little ring of steel."""
    rnd, out, low = random.Random(1), [], 0.0
    for i in range(int(RATE * seconds)):
        t = i / RATE
        n = rnd.uniform(-1, 1)
        low += 0.25 * (n - low)
        v = 0.35 * (n - low) * (t / 0.38) if t < 0.38 else 0.0
        if t >= 0.38:
            u = t - 0.38
            v = 0.8 * math.sin(2 * math.pi * 70 * u) * math.exp(-u * 16) + 0.5 * low * math.exp(-u * 30)
            v += 0.14 * (math.sin(2 * math.pi * 1870 * u) + math.sin(2 * math.pi * 2930 * u)) * math.exp(-u * 7)
        out.append(v)
    peak = max(abs(v) for v in out)
    return [v / peak * 0.85 for v in out]


def trap_door(seconds=1.1):
    """The gallows: a lever clack, a wooden bang, then rope creaking."""
    rnd, out, low = random.Random(2), [], 0.0
    for i in range(int(RATE * seconds)):
        t = i / RATE
        low += 0.18 * (rnd.uniform(-1, 1) - low)
        v = 0.5 * low * math.exp(-t * 90)
        if t >= 0.12:
            u = t - 0.12
            v += 0.7 * math.sin(2 * math.pi * 110 * u) * math.exp(-u * 20) + 1.2 * low * math.exp(-u * 26)
        if t >= 0.45:
            u = t - 0.45
            v += 0.13 * math.sin(2 * math.pi * (210 + 40 * math.sin(9 * u)) * u) * abs(math.sin(38 * u)) * math.exp(-u * 3)
        out.append(max(-0.95, min(0.95, v)))
    return out


def archon_arrives(seconds=3.5):
    """A ruler at the gate: a low bell with a swelling choir-like fifth under it."""
    out = []
    for i in range(int(RATE * seconds)):
        t = i / RATE
        bell = sum(a * math.sin(2 * math.pi * 110 * h * t) * math.exp(-t * d)
                   for h, a, d in ((1, 0.35, 0.8), (2.0, 0.2, 1.2), (2.4, 0.16, 1.5), (3.76, 0.1, 2.4), (5.2, 0.06, 3.5)))
        swell = math.sin(math.pi * min(1.0, t / seconds)) ** 2
        choir = sum(math.sin(2 * math.pi * f * t + 1.5 * math.sin(2 * math.pi * 5 * t)) for f in (55, 82.5, 165, 247.5)) / 4
        out.append(min(1.0, t / 0.004) * bell + 0.3 * swell * choir)
    return out


def write_wav(path, samples):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(v * 32767)) for v in samples))


if __name__ == "__main__":
    write_wav(os.path.join(ROOT, "Sounds", "HP", "EffigyWail.wav"), wail())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "RiteStart.wav"), drone())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "SoulRelease.wav"), release())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "Piccolo.wav"), piccolo())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "Violin.wav"), bowed())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "Guitar.wav"), plucked())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "Drums.wav"), drum())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "Tuba.wav"), brass())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "Trombone.wav"), trombone_shot())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "TromboneKill.wav"), sad_trombone())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "Peebo.wav"), peebo())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "BladeFall.wav"), blade_fall())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "TrapDoor.wav"), trap_door())
    write_wav(os.path.join(ROOT, "Sounds", "HP", "ArchonArrives.wav"), archon_arrives())
