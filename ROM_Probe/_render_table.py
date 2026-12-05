# -*- coding: utf-8 -*-
"""
Сводная таблица протокола в PNG — по РЕАЛЬНОЙ модели Roxy.

    blender -b --factory-startup -P _render_table.py

Читает rom_manifest.json, который пишет сам инструмент, и рисует таблицу:
сустав | роль | плоскость | ось | диапазон | окна удержания.
Это то, по чему удобно сверять рэгдолл, не открывая CSV.
"""
import json
import os
import struct
import zlib

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
JSON_PATH = os.path.join(HERE, "_roxy_manifest", "rom_manifest.json")

BG = (0.09, 0.10, 0.12)
HEAD_BG = (0.16, 0.19, 0.26)
ROWS = [(0.13, 0.14, 0.17), (0.11, 0.12, 0.15)]
TXT = (0.90, 0.93, 1.0)
DIM = (0.62, 0.68, 0.80)
ACCENT = (1.0, 0.62, 0.22)
WARN = (0.95, 0.45, 0.35)
LINE = (0.22, 0.25, 0.32)

FONT = {
    "A": ("010", "101", "111", "101", "101"), "B": ("110", "101", "110", "101", "110"),
    "C": ("011", "100", "100", "100", "011"), "D": ("110", "101", "101", "101", "110"),
    "E": ("111", "100", "110", "100", "111"), "F": ("111", "100", "110", "100", "100"),
    "G": ("011", "100", "101", "101", "011"), "H": ("101", "101", "111", "101", "101"),
    "I": ("111", "010", "010", "010", "111"), "J": ("001", "001", "001", "101", "010"),
    "K": ("101", "101", "110", "101", "101"), "L": ("100", "100", "100", "100", "111"),
    "M": ("101", "111", "111", "101", "101"), "N": ("101", "111", "111", "111", "101"),
    "O": ("010", "101", "101", "101", "010"), "P": ("110", "101", "110", "100", "100"),
    "Q": ("010", "101", "101", "111", "011"), "R": ("110", "101", "110", "101", "101"),
    "S": ("011", "100", "010", "001", "110"), "T": ("111", "010", "010", "010", "010"),
    "U": ("101", "101", "101", "101", "011"), "V": ("101", "101", "101", "010", "010"),
    "W": ("101", "101", "111", "111", "101"), "X": ("101", "101", "010", "101", "101"),
    "Y": ("101", "101", "010", "010", "010"), "Z": ("111", "001", "010", "100", "111"),
    "0": ("111", "101", "101", "101", "111"), "1": ("010", "110", "010", "010", "111"),
    "2": ("110", "001", "010", "100", "111"), "3": ("110", "001", "010", "001", "110"),
    "4": ("101", "101", "111", "001", "001"), "5": ("111", "100", "110", "001", "110"),
    "6": ("011", "100", "111", "101", "111"), "7": ("111", "001", "010", "010", "010"),
    "8": ("111", "101", "111", "101", "111"), "9": ("111", "101", "111", "001", "110"),
    " ": ("000", "000", "000", "000", "000"), ".": ("000", "000", "000", "000", "010"),
    "-": ("000", "000", "111", "000", "000"), ":": ("000", "010", "000", "010", "000"),
    "+": ("000", "010", "111", "010", "000"), "/": ("001", "001", "010", "100", "100"),
    "_": ("000", "000", "000", "000", "111"), "(": ("001", "010", "010", "010", "001"),
    ")": ("100", "010", "010", "010", "100"),
}


def text(px, x, y, s, color, scl=2):
    for ch in str(s).upper():
        g = FONT.get(ch, FONT[" "])
        for ry, row in enumerate(g):
            for rx, bit in enumerate(row):
                if bit != "1":
                    continue
                for dx in range(scl):
                    for dy in range(scl):
                        xx, yy = x + rx * scl + dx, y + ry * scl + dy
                        if 0 <= xx < px.shape[1] and 0 <= yy < px.shape[0]:
                            px[yy, xx, :3] = color
        x += 4 * scl


def write_png(path, rgba):
    h, w = rgba.shape[:2]
    data = (np.clip(rgba, 0.0, 1.0) * 255).astype(np.uint8)
    raw = bytearray()
    for row in data:
        raw.append(0)
        raw.extend(row.tobytes())

    def chunk(tag, payload):
        return (struct.pack(">I", len(payload)) + tag + payload
                + struct.pack(">I", zlib.crc32(tag + payload) & 0xFFFFFFFF))

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 9))
    png += chunk(b"IEND", b"")
    with open(path, "wb") as fh:
        fh.write(png)


def main():
    doc = json.load(open(JSON_PATH, encoding="utf-8"))

    cols = [("RIG BONE", 230), ("ROLE", 100), ("PLANE", 140), ("AXIS", 70),
            ("SIGN", 70), ("RANGE", 140), ("HOLD WINDOWS", 250)]
    width = sum(c[1] for c in cols) + 40
    row_h = 28
    header_h = 42
    title_h = 96

    rows = []
    for bone in sorted(doc["joints"], key=lambda b: (b.lower(), b)):
        j = doc["joints"][bone]
        for dof in j["dof"]:
            wins = ", ".join(f"{w['from']}-{w['to']}" for w in dof["hold_windows"])
            rows.append([bone, dof["role"], dof["plane"], dof["local_axis"],
                         "+" if dof["sign"] > 0 else "-",
                         f"{dof['min_deg']:+.0f}..{dof['max_deg']:+.0f}", wins])

    height = title_h + header_h + row_h * len(rows) + 46
    px = np.zeros((height, width, 4), dtype=np.float32)
    px[..., 3] = 1.0
    px[..., :3] = BG

    text(px, 20, 16, "ROM MOBILITY PROTOCOL", ACCENT, 3)
    text(px, 20, 42, "ROXY RAGDOLL  T-POSE START", DIM, 2)
    text(px, 20, 60,
         f"FRAMES {doc['frame_start']}-{doc['frame_end']}   {doc['fps']} FPS   "
         f"DWELL {doc['dwell_frames']}   JOINTS {len(doc['joints'])}   "
         f"DOF {len(rows)}", DIM, 2)
    text(px, 20, 78,
         "ONE AXIS AT A TIME  |  MIRRORED L/R  |  HOLD = MEASUREMENT WINDOW",
         WARN, 1)

    y = title_h
    px[y:y + header_h, :, :3] = HEAD_BG
    x = 20
    for name, w in cols:
        text(px, x + 8, y + 14, name, TXT, 2)
        x += w

    y += header_h
    for i, row in enumerate(rows):
        px[y:y + row_h, :, :3] = ROWS[i % 2]
        x = 20
        for (name, w), val in zip(cols, row):
            color = TXT if name in ("RIG BONE", "RANGE") else DIM
            if name == "ROLE":
                color = ACCENT if val in ("bend", "twist") else TXT
            text(px, x + 8, y + 9, val, color, 2)
            x += w
        y += row_h

    px[y:y + 2, 20:width - 20, :3] = LINE
    text(px, 20, y + 14,
         "PLANE IS MEASURED IN T-POSE FROM THE ROTATION AXIS, NOT FROM THE LIMB DIRECTION",
         DIM, 1)

    out = os.path.join(HERE, "rom_protocol_table.png")
    write_png(out, px)
    print(f"[png] {out}  ({len(rows)} DOF, {len(doc['joints'])} joints)")


main()
