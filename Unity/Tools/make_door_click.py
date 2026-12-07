"""Synthesize the Back Door latch sound (#110) as a mono 44.1 kHz WAV.

A short metallic latch click followed by a soft wooden thump. Generated here, so it carries no
third-party licence (CC0).

    python Unity/Tools/make_door_click.py Unity/JewelryShop/Assets/Audio/Sfx/BackDoorLatch.wav
"""
import math
import random
import struct
import sys
import wave

RATE = 44100
LENGTH_S = 0.5


def sample(t, noise):
    click = (noise * math.exp(-t / 0.004) * 0.6
             + math.sin(2 * math.pi * 2400 * t) * math.exp(-t / 0.01) * 0.4)
    dt = t - 0.05
    thump = math.sin(2 * math.pi * 110 * dt) * math.exp(-dt / 0.06) if dt >= 0 else 0.0
    return click + 0.8 * thump


def main(path):
    rng = random.Random(110)  # fixed seed: the same file every run
    frames = [sample(i / RATE, rng.uniform(-1.0, 1.0)) for i in range(int(RATE * LENGTH_S))]
    peak = max(abs(f) for f in frames)
    with wave.open(path, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(b"".join(struct.pack("<h", int(f / peak * 0.7 * 32767)) for f in frames))


if __name__ == "__main__":
    main(sys.argv[1])
