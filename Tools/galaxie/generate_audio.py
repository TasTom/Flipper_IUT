"""Génère l'ambiance musicale originale de Galaxie : un bourdon spatial en boucle parfaite,
des nappes qui respirent lentement et des étoiles cristallines égrenées en arpèges.

Sortie : Assets/Audio/Galaxie/AmbianceGalaxie.wav (32 s, 22,05 kHz, stéréo, 16 bits).
Toutes les fréquences sont des multiples entiers de 1/32 Hz pour que la boucle boucle sans clic.
"""
from __future__ import annotations

import os
import wave

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Audio", "Galaxie", "AmbianceGalaxie.wav")

SR = 22050
DURATION = 32.0
N = int(SR * DURATION)


def tone(freq: float, phase: float = 0.0) -> np.ndarray:
    t = np.arange(N, dtype=np.float64) / SR
    return np.sin(2.0 * np.pi * freq * t + phase)


def lfo(cycles: int, phase: float = 0.0) -> np.ndarray:
    t = np.arange(N, dtype=np.float64) / SR
    return 0.5 + 0.5 * np.sin(2.0 * np.pi * (cycles / DURATION) * t + phase)


def main() -> None:
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    left = np.zeros(N, dtype=np.float64)
    right = np.zeros(N, dtype=np.float64)

    # Bourdon grave : fondamentale, quinte et octave, avec une respiration lente.
    drone = [
        (55.0, 0.34, 1, 0.0, 0.0),
        (82.5, 0.18, 2, 1.2, 0.15),
        (110.0, 0.22, 1, 2.4, -0.15),
        (165.0, 0.10, 3, 0.7, 0.3),
    ]
    for freq, amp, cycles, phase, pan in drone:
        wave_ = tone(freq, phase) * (0.45 + 0.55 * lfo(cycles, phase))
        left += wave_ * amp * (1.0 - max(0.0, pan))
        right += wave_ * amp * (1.0 + min(0.0, pan))

    # Nappe suspendue : accord mineur ouvert qui se colore lentement.
    pad_notes = [
        (220.0, 0.12, 2, 0.3, -0.45),
        (275.0, 0.09, 3, 1.7, 0.45),
        (330.0, 0.11, 1, 2.9, -0.25),
        (440.0, 0.075, 2, 4.1, 0.35),
        (495.0, 0.05, 4, 5.0, -0.1),
        (660.0, 0.035, 3, 0.9, 0.55),
    ]
    for freq, amp, cycles, phase, pan in pad_notes:
        # Léger vibrato périodique pour éviter un timbre électronique trop fixe.
        t = np.arange(N, dtype=np.float64) / SR
        vibrato = 0.0018 * np.sin(2.0 * np.pi * (cycles / DURATION) * t + phase)
        wave_ = np.sin(2.0 * np.pi * freq * t + phase + vibrato * freq)
        wave_ *= 0.35 + 0.65 * lfo(cycles, phase * 0.7)
        left += wave_ * amp * (1.0 - max(0.0, pan))
        right += wave_ * amp * (1.0 + min(0.0, pan))

    # Étoiles cristallines : petites pluies d'arpèges sur une gamme pentatonique de La mineur.
    rng = np.random.default_rng(20261222)
    scale = [440.0, 523.25, 587.33, 659.25, 783.99, 880.0, 1046.5, 1174.66, 1318.5]
    step = 0.5
    for index in range(int((DURATION - 2.0) / step)):
        if rng.random() < 0.22:
            continue
        start = index * step + rng.uniform(-0.04, 0.04)
        freq = scale[int(rng.integers(0, len(scale)))]
        length = min(2.4, DURATION - start)
        count = int(length * SR)
        if count <= 0:
            continue
        start_idx = int(max(0.0, start) * SR)
        count = min(count, N - start_idx)
        if count <= 0:
            continue
        tt = np.arange(count, dtype=np.float64) / SR
        attack = np.minimum(1.0, tt / 0.012)
        decay = np.exp(-tt * (2.4 + rng.uniform(0.0, 1.2)))
        sparkle = (np.sin(2.0 * np.pi * freq * tt) + 0.35 * np.sin(2.0 * np.pi * freq * 2.01 * tt)) * attack * decay
        amp = rng.uniform(0.025, 0.065)
        pan = rng.uniform(-0.75, 0.75)
        left[start_idx:start_idx + count] += sparkle * amp * (1.0 - max(0.0, pan))
        right[start_idx:start_idx + count] += sparkle * amp * (1.0 + min(0.0, pan))

    # Fondu circulaire très court aux extrémités pour un raccord propre.
    edge = int(0.02 * SR)
    ramp = np.linspace(0.0, 1.0, edge)
    for channel in (left, right):
        channel[:edge] *= ramp
        channel[-edge:] *= ramp[::-1]

    stereo = np.stack([left, right], axis=1)
    peak = np.max(np.abs(stereo))
    if peak > 0:
        stereo = stereo / peak * 0.72
    pcm = np.clip(stereo * 32767.0, -32768, 32767).astype("<i2")

    with wave.open(OUT, "wb") as wav:
        wav.setnchannels(2)
        wav.setsampwidth(2)
        wav.setframerate(SR)
        wav.writeframes(pcm.tobytes())

    print("écrit", OUT, f"({os.path.getsize(OUT)} octets)")


if __name__ == "__main__":
    main()
