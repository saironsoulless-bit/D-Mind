# -*- coding: utf-8 -*-
"""
Визуальная проверка: рисует скелет в контрольных кадрах в PNG-контактный лист.

    blender -b --factory-startup -P _render_check.py

Фронтальный и боковой вид на каждое крайнее положение сустава —
видно, что колено гнётся назад, локоть вперёд, рука поднимается вверх и т.д.
"""
import math
import os
import struct
import sys
import zlib

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import _blender_test as T   # переиспользуем построение рига и загрузку скрипта

CELL_W, CELL_H = 240, 300
COLS, ROWS = 4, 3
MARGIN = 10
BG = 0.10
BONE = (0.85, 0.88, 0.95)
JOINT = (1.0, 0.55, 0.15)

SHORT = {
    "Spine": "SPINE", "Spine1": "SPINE1", "Spine2": "SPINE2",
    "Neck": "NECK", "Head": "HEAD",
    "LeftArm": "L.ARM", "RightArm": "R.ARM",
    "LeftForeArm": "L.FOREARM", "RightForeArm": "R.FOREARM",
    "LeftHand": "L.HAND", "RightHand": "R.HAND",
    "LeftUpLeg": "L.THIGH", "RightUpLeg": "R.THIGH",
    "LeftLeg": "L.SHIN", "RightLeg": "R.SHIN",
    "LeftFoot": "L.FOOT", "RightFoot": "R.FOOT",
}


def line(px, x0, y0, x1, y1, color):
    n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    for t in np.linspace(0.0, 1.0, max(n, 2)):
        x = int(round(x0 + (x1 - x0) * t))
        y = int(round(y0 + (y1 - y0) * t))
        for dx in (0, 1):
            for dy in (0, 1):
                xx, yy = x + dx, y + dy
                if 0 <= xx < px.shape[1] and 0 <= yy < px.shape[0]:
                    px[yy, xx, :3] = color


def dot(px, x, y, color, r=3):
    for dx in range(-r, r + 1):
        for dy in range(-r, r + 1):
            if dx * dx + dy * dy > r * r:
                continue
            xx, yy = int(round(x)) + dx, int(round(y)) + dy
            if 0 <= xx < px.shape[1] and 0 <= yy < px.shape[0]:
                px[yy, xx, :3] = color


def project(v, view, scale, cx, cy):
    """view='front' -> (X,Z); view='side' -> (Y,Z). Мировая точка -> пиксель клетки."""
    if view == "front":
        u, w = v.x, v.z
    else:
        u, w = v.y, v.z
    return cx + u * scale, cy - w * scale


def draw_pose(px, rig, view, scale, cx, cy, highlight=None):
    for pb in rig.pose.bones:
        h = project(pb.head, view, scale, cx, cy)
        t = project(pb.tail, view, scale, cx, cy)
        hot = highlight and pb.name.endswith(highlight)
        col = JOINT if hot else BONE
        line(px, h[0], h[1], t[0], t[1], col)
        dot(px, h[0], h[1], (0.50, 0.56, 0.68), 1)
        dot(px, t[0], t[1], col, 2 if hot else 1)


# крошечный 3x5 шрифт, чтобы подписать клетки без внешних зависимостей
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
    " ": ("000", "000", "000", "000", "000"), ":": ("000", "010", "000", "010", "000"),
    "-": ("000", "000", "111", "000", "000"),
}


def text(px, x, y, s, color, scl=2):
    for ch in s.upper():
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
    """Пишет PNG вручную: rgba — массив (H,W,4) float 0..1, строка 0 = верх."""
    h, w = rgba.shape[:2]
    data = (np.clip(rgba, 0.0, 1.0) * 255).astype(np.uint8)

    raw = bytearray()
    for row in data:                       # сверху вниз, как и рисуем
        raw.append(0)                      # фильтр None
        raw.extend(row.tobytes())

    def chunk(tag, payload):
        c = struct.pack(">I", len(payload)) + tag + payload
        return c + struct.pack(">I", zlib.crc32(tag + payload) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 9))
    png += chunk(b"IEND", b"")
    with open(path, "wb") as fh:
        fh.write(png)


def build_sheet(rig, picks, view, out_path):
    """picks: список (frame, label). Автоподбор масштаба под все позы сразу."""
    W = COLS * CELL_W
    H = ROWS * CELL_H
    sheet = np.zeros((H, W, 4), dtype=np.float32)
    sheet[..., 3] = 1.0
    sheet[..., :3] = BG

    scene = bpy.context.scene

    # масштаб: самая широкая поза должна влезть в клетку
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for frame, _ in picks:
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        for pb in rig.pose.bones:
            for v in (pb.head, pb.tail):
                lo.x, lo.y, lo.z = min(lo.x, v.x), min(lo.y, v.y), min(lo.z, v.z)
                hi.x, hi.y, hi.z = max(hi.x, v.x), max(hi.y, v.y), max(hi.z, v.z)

    if view == "front":
        span_u, span_w = hi.x - lo.x, hi.z - lo.z
    else:
        span_u, span_w = hi.y - lo.y, hi.z - lo.z
    pad = 26
    scale = min((CELL_W - 2 * pad) / max(span_u, 1e-3),
                (CELL_H - 2 * pad - 18) / max(span_w, 1e-3))
    # центр по высоте фигуры
    mid_w = 0.5 * (lo.z + hi.z)
    mid_u = 0.5 * ((lo.x + hi.x) if view == "front" else (lo.y + hi.y))

    for idx, (frame, label) in enumerate(picks[:COLS * ROWS]):
        r, c = divmod(idx, COLS)
        x0 = c * CELL_W
        y0 = H - (r + 1) * CELL_H
        cell = sheet[y0:y0 + CELL_H, x0:x0 + CELL_W]
        cell[..., :3] = BG * 1.15
        cell[0, :, :3] = 0.22
        cell[-1, :, :3] = 0.22
        cell[:, 0, :3] = 0.22
        cell[:, -1, :3] = 0.22

        scene.frame_set(frame)
        bpy.context.view_layer.update()

        # сдвигаем так, чтобы фигура была по центру клетки
        cx = CELL_W * 0.5 - mid_u * scale
        cy = (CELL_H - 18) * 0.5 + mid_w * scale
        draw_pose(cell, rig, view, scale, cx, cy, label)

        # земля
        gy = int(round(cy - 0.0 * scale))
        if 0 <= gy < CELL_H:
            cell[gy, 8:CELL_W - 8, :3] = (0.30, 0.34, 0.42)

        text(cell, 6, 6, f"{SHORT.get(label, label)} {frame}", (0.90, 0.93, 1.0), 2)

    write_png(out_path, sheet)
    print(f"[png] {out_path}")
    return out_path


def main():
    T.wipe_scene()
    rig = T.build_rig()
    g = T.load_script()
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="POSE")
    g["REPORT_ONLY"] = False
    g["main"]()

    plan, _ = g["build_plan"](rig)
    picks = []
    for item in plan:
        best = None
        for bone in item["bones"]:
            pbname = bone["pb"].name
            path = f'pose.bones["{pbname}"].rotation_euler'
            for fc in rig.animation_data.action.fcurves:
                if fc.data_path != path:
                    continue
                for kp in fc.keyframe_points:
                    if abs(kp.co[1]) > 1e-6:
                        cand = (abs(kp.co[1]), int(kp.co[0]), bone["name"])
                        if best is None or cand[0] > best[0]:
                            best = cand
        if best:
            picks.append((best[1], best[2]))

    # 12 клеток: по одному крайнему кадру на сустав
    picks = picks[:COLS * ROWS]
    build_sheet(rig, picks, "front", os.path.join(HERE, "rom_front.png"))
    build_sheet(rig, picks, "side", os.path.join(HERE, "rom_side.png"))
    print("[ok] картинки готовы: " + ", ".join(n for _, n in picks))


main()
