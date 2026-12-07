"""Synthesize the Front Door shop bell (#110) as a mono 44.1 kHz WAV.

Two small brass bells struck one after the other, built from inharmonic partials with
exponential decay. Generated here, so it carries no third-party licence (CC0).

    python Unity/Tools/make_shop_bell.py Unity/JewelryShop/Assets/Audio/Sfx/ShopBell.wav
"""
import math
import struct
import sys
import wave

RATE = 44100
LENGTH_S = 1.6
# (ratio to fundamental, relative amplitude, decay per second) of a small bell.
PARTIALS = [(1.0, 1.0, 3.0), (2.0, 0.55, 4.5), (2.76, 0.4, 6.0), (5.4, 0.25, 9.0),
            (8.93, 0.12, 14.0)]
STRIKES = [(0.0, 1568.0, 1.0), (0.09, 1975.5, 0.8)]  # (start s, fundamental Hz G6/B6, gain)


def sample(t):
    total = 0.0
    for start, base, gain in STRIKES:
        dt = t - start
        if dt < 0:
            continue
        attack = min(1.0, dt / 0.002)
        for ratio, amp, decay in PARTIALS:
            envelope = gain * amp * attack * math.exp(-decay * dt)
            total += envelope * math.sin(2 * math.pi * base * ratio * dt)
    return total


def main(path):
    frames = [sample(i / RATE) for i in range(int(RATE * LENGTH_S))]
    peak = max(abs(f) for f in frames)
    with wave.open(path, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(b"".join(struct.pack("<h", int(f / peak * 0.8 * 32767)) for f in frames))


if __name__ == "__main__":
    main(sys.argv[1])
