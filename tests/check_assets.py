#!/usr/bin/env python3
"""Validate both animation strips and all built-in sound effects."""
import struct, sys, wave, zlib
from array import array
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SIZE, FRAMES = 192, 25

def die(msg):
    raise SystemExit(f"FAIL: {msg}")

def decode_png(path):
    data = path.read_bytes()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        die("PNG: bad signature")
    pos, idat, header, done = 8, bytearray(), None, False
    while pos + 12 <= len(data):
        n = int.from_bytes(data[pos:pos + 4], "big")
        kind = data[pos + 4:pos + 8]
        payload = data[pos + 8:pos + 8 + n]
        crc = int.from_bytes(data[pos + 8 + n:pos + 12 + n], "big")
        if len(payload) != n or zlib.crc32(kind + payload) & 0xFFFFFFFF != crc:
            die("PNG: truncated chunk or bad CRC")
        pos += 12 + n
        if kind == b"IHDR": header = struct.unpack(">IIBBBBB", payload)
        elif kind == b"IDAT": idat += payload
        elif kind == b"IEND": done = True; break
    if header is None or not done or not idat: die("PNG: missing IHDR/IDAT/IEND")
    w, h, depth, color, comp, filt, interlace = header
    if (depth, color, comp, filt, interlace) != (8, 6, 0, 0, 0):
        die("PNG: must be non-interlaced 8-bit RGBA")
    raw, stride = zlib.decompress(idat), w * 4
    if len(raw) != h * (stride + 1):
        die("PNG: unexpected decompressed size")
    out, prev = bytearray(h * stride), bytearray(stride)
    for y in range(h):
        start = y * (stride + 1)
        mode, row = raw[start], bytearray(raw[start + 1:start + 1 + stride])
        if mode:
            for i in range(stride):
                a = row[i - 4] if i >= 4 else 0
                b = prev[i]
                if mode == 1: pred = a
                elif mode == 2: pred = b
                elif mode == 3: pred = (a + b) >> 1
                elif mode == 4:
                    c = prev[i - 4] if i >= 4 else 0
                    p = a + b - c
                    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                    pred = a if pa <= pb and pa <= pc else b if pb <= pc else c
                else: die(f"PNG: unknown filter type {mode}")
                row[i] = (row[i] + pred) & 255
        out[y * stride:(y + 1) * stride] = row
        prev = row
    return w, h, bytes(out)

def check_png(name, count):
    w, h, pixels = decode_png(ROOT / "assets" / name)
    if (w, h) != (SIZE, SIZE * count): die(f"PNG: bad size {w}x{h}")
    stride, frames = w * 4, []
    for y in range(count):
        frame = pixels[y * SIZE * stride:(y + 1) * SIZE * stride]
        alpha = frame[3::4]
        transparent = alpha.count(0)
        corners = alpha[0], alpha[SIZE - 1], alpha[-SIZE], alpha[-1]
        if transparent < len(alpha) // 5 or transparent == len(alpha) or any(corners):
            die(f"PNG: frame {y} needs transparent background and visible content")
        frames.append(frame)
    if name == "chick.png":
        if frames[0] != frames[-1] or len(set(frames)) != count - 1: die("dribble sequence")
        # The right-hand side is the basketball. Check actual opaque pixels against the hotspot.
        def bottom(frame):
            return max(y for y in range(SIZE)
                       if max(frame[(y*SIZE+151)*4+3:(y*SIZE+160)*4:4]) >= 128)
        if abs(bottom(frames[10]) + 1 - SIZE * .965) > 1.5: die("ball-tip alignment")
        if bottom(frames[10]) - bottom(frames[0]) < 30: die("ball does not travel")
    else:
        if len(set(frames)) != count: die("run must have distinct phases")
        feet = [f[SIZE*152*4:] for f in frames]
        if len(set(feet)) != count: die("feet should change with each step")
        for frame in frames:
            alpha = frame[3::4]
            if any(alpha[:w]+alpha[-w:]+alpha[::w]+alpha[w-1::w]): die("clipped run frame")

def check_wav(name):
    with wave.open(str(ROOT / "assets" / name), "rb") as w:
        channels, width, rate, frames = (
            w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes())
        compression, raw = w.getcomptype(), w.readframes(frames)
    if (channels, width, rate, compression) != (1, 2, 24000, "NONE"):
        die("WAV: expected mono 16-bit PCM at 24000 Hz")
    if not frames or len(raw) != frames * 2:
        die("WAV: missing or truncated data")
    duration = frames / rate
    if name == "cluck.wav" and not 0.12 <= duration <= 0.4: die("unexpected cluck length")
    if name in ("ask.wav","reverse.wav","wow.wav") and not 0.7 <= duration < 1:
        die(f"{name}: expected a short click voice, got {duration:.3f}s")
    samples = array("h"); samples.frombytes(raw)
    if sys.byteorder != "little": samples.byteswap()
    peak = max(abs(s) for s in samples)
    rms = (sum(s * s for s in samples) / len(samples)) ** 0.5 / 32768
    if peak >= 32767: die("WAV: clipping detected")
    if not 0.01 <= rms <= 0.6: die(f"WAV: unreasonable RMS {rms:.4f}")
    print(name, f"{duration:.3f} s, peak {peak}, RMS {rms:.4f}")

if __name__ == "__main__":
    check_png("chick.png",FRAMES)
    check_png("run.png",24)
    for name in ("cluck.wav","ask.wav","reverse.wav","wow.wav"):
        check_wav(name)
    if (ROOT / "assets/song.wav").exists(): check_wav("song.wav")
    print("OK: dribble, hotspot, stride, audio")
