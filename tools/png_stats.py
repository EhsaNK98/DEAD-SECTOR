#!/usr/bin/env python3
"""Small dependency-free PNG summary used by the Android emulator smoke test."""
import json
import struct
import sys
import zlib


def paeth(a, b, c):
    p = a + b - c
    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
    if pa <= pb and pa <= pc:
        return a
    if pb <= pc:
        return b
    return c


def summarize(path):
    data = open(path, "rb").read()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG")
    pos = 8
    idat = []
    header = None
    while pos + 12 <= len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        kind = data[pos + 4:pos + 8]
        chunk = data[pos + 8:pos + 8 + length]
        pos += 12 + length
        if kind == b"IHDR":
            header = struct.unpack(">IIBBBBB", chunk)
        elif kind == b"IDAT":
            idat.append(chunk)
        elif kind == b"IEND":
            break
    if header is None:
        raise ValueError("PNG has no IHDR")
    width, height, depth, color_type, compression, filter_method, interlace = header
    if depth != 8 or interlace != 0 or compression != 0 or filter_method != 0:
        raise ValueError("unsupported PNG encoding")
    channels = {0: 1, 2: 3, 4: 2, 6: 4}.get(color_type)
    if channels is None:
        raise ValueError("unsupported PNG color type")
    raw = zlib.decompress(b"".join(idat))
    stride = width * channels
    if len(raw) != (stride + 1) * height:
        raise ValueError("unexpected PNG data length")
    previous = bytearray(stride)
    cursor = 0
    nonblack = 0
    luminance_sum = 0
    colors = set()
    for _ in range(height):
        filter_type = raw[cursor]
        cursor += 1
        row = bytearray(raw[cursor:cursor + stride])
        cursor += stride
        for i in range(stride):
            left = row[i - channels] if i >= channels else 0
            up = previous[i]
            upper_left = previous[i - channels] if i >= channels else 0
            if filter_type == 1:
                row[i] = (row[i] + left) & 255
            elif filter_type == 2:
                row[i] = (row[i] + up) & 255
            elif filter_type == 3:
                row[i] = (row[i] + ((left + up) // 2)) & 255
            elif filter_type == 4:
                row[i] = (row[i] + paeth(left, up, upper_left)) & 255
            elif filter_type != 0:
                raise ValueError("unsupported PNG row filter")
        for i in range(0, stride, channels):
            if color_type in (2, 6):
                red, green, blue = row[i], row[i + 1], row[i + 2]
            else:
                red = green = blue = row[i]
            luminance = (red * 299 + green * 587 + blue * 114) // 1000
            luminance_sum += luminance
            if max(red, green, blue) > 8:
                nonblack += 1
            if len(colors) < 4096:
                colors.add((red, green, blue))
        previous = row
    pixels = width * height
    return {
        "width": width,
        "height": height,
        "pixels": pixels,
        "nonblack_pixels": nonblack,
        "nonblack_percent": round(100.0 * nonblack / max(1, pixels), 3),
        "mean_luminance": round(luminance_sum / max(1, pixels), 3),
        "sampled_unique_colors": len(colors),
    }


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("usage: png_stats.py screenshot.png")
    print(json.dumps(summarize(sys.argv[1]), sort_keys=True))
