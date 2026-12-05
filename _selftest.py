# -*- coding: utf-8 -*-
"""
Headless-проверка rom_mobility_test.py без Blender.
Подменяет bpy / mathutils синтетическим Mixamo-подобным ригом и проверяет,
что калибровка осей, знаки и тайминг действительно работают.
Запуск:  python _selftest.py
"""
import math
import sys
import types
import runpy

# ---------------------------------------------------------------- mathutils

class V:
    __slots__ = ("x", "y", "z")

    def __init__(self, t=(0.0, 0.0, 0.0)):
        if not hasattr(t, "__getitem__"):
            t = tuple(t)
        self.x, self.y, self.z = float(t[0]), float(t[1]), float(t[2])

    def __add__(self, o):
        return V((self.x + o.x, self.y + o.y, self.z + o.z))

    def __sub__(self, o):
        return V((self.x - o.x, self.y - o.y, self.z - o.z))

    def __neg__(self):
        return V((-self.x, -self.y, -self.z))

    def __mul__(self, s):
        return V((self.x * s, self.y * s, self.z * s))

    __rmul__ = __mul__

    def dot(self, o):
        return self.x * o.x + self.y * o.y + self.z * o.z

    def cross(self, o):
        return V((self.y * o.z - self.z * o.y,
                  self.z * o.x - self.x * o.z,
                  self.x * o.y - self.y * o.x))

    def normalized(self):
        n = math.sqrt(self.dot(self))
        return V((self.x / n, self.y / n, self.z / n)) if n else V()

    @property
    def length(self):
        return math.sqrt(self.dot(self))

    def copy(self):
        return V((self.x, self.y, self.z))

    def __getitem__(self, i):
        return (self.x, self.y, self.z)[i]

    def __setitem__(self, i, val):
        setattr(self, ("x", "y", "z")[i], float(val))

    def __repr__(self):
        return f"V({self.x:.3f},{self.y:.3f},{self.z:.3f})"


def mat_from_euler(e):
    """XYZ-эйлер -> матрица 3x3 (список строк), как в Blender: R = Rz@Ry@Rx."""
    cx, sx = math.cos(e[0]), math.sin(e[0])
    cy, sy = math.cos(e[1]), math.sin(e[1])
    cz, sz = math.cos(e[2]), math.sin(e[2])
    return [
        [cz * cy, cz * sy * sx - sz * cx, cz * sy * cx + sz * sx],
        [sz * cy, sz * sy * sx + cz * cx, sz * sy * cx - cz * sx],
        [-sy,     cy * sx,                cy * cx],
    ]


def mmul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)] for i in range(3)]


def mvec(m, v):
    return V((sum(m[i][k] * v[k] for k in range(3)) for i in range(3)))


class Euler:
    def __init__(self, t=(0.0, 0.0, 0.0)):
        self.v = [float(t[0]), float(t[1]), float(t[2])]

    def __getitem__(self, i):
        return self.v[i]

    def __setitem__(self, i, val):
        self.v[i] = float(val)

    def copy(self):
        return Euler(self.v)

    def __repr__(self):
        return f"Euler({self.v})"


# --------------------------------------------------------------------- bpy

KEYS = []          # (bone_name, index, frame, value)


class FakeFCurve:
    def __init__(self):
        self.keyframe_points = []

    def update(self):
        pass


class KeyPoint:
    interpolation = "BEZIER"
    handle_left_type = "AUTO_CLAMPED"
    handle_right_type = "AUTO_CLAMPED"


class Action:
    def __init__(self, name="Action"):
        self.name = name
        self.use_fake_user = False
        self.fcurves = []


class Mat3:
    """Матрица 3x3: columns = локальные оси в мировых координатах."""

    def __init__(self, cols):
        self.cols = [[float(c[0]), float(c[1]), float(c[2])] for c in cols]

    def to_3x3(self):
        return self

    def normalized(self):
        return self

    def __matmul__(self, v):
        if isinstance(v, Mat3):
            raise TypeError("matrix @ matrix not supported in fake")
        return V((sum(self.cols[k][i] * v[k] for k in range(3)) for i in range(3)))


class Bone:
    def __init__(self, name, head, direction, length):
        self.name = name
        self.head = head
        by = direction.normalized()
        ref = V((0, 0, 1)) if abs(by.z) < 0.9 else V((0, -1, 0))
        bx = by.cross(ref).normalized()
        bz = bx.cross(by)
        self.matrix_local = Mat3([bx, by, bz])
        self.length = length


class PoseBone:
    def __init__(self, bone):
        self.bone = bone
        self.name = bone.name
        self.rotation_mode = "QUATERNION"
        self.rotation_euler = Euler()
        self.constraints = []

    @property
    def head(self):
        return self.bone.head.copy()

    @property
    def tail(self):
        r = mat_from_euler(self.rotation_euler.v)
        local = mvec(r, V((0.0, self.bone.length, 0.0)))
        return self.bone.head + self.bone.matrix_local @ local

    def keyframe_insert(self, path, index=-1, frame=0, group=""):
        if path != "rotation_euler" or index < 0:
            raise AssertionError(f"unexpected keyframe_insert {path} {index}")
        KEYS.append((self.name, index, int(frame), self.rotation_euler[index]))


class BoneCollection:
    def __init__(self, bones):
        self._b = {pb.name: pb for pb in bones}

    def __iter__(self):
        return iter(self._b.values())

    def __len__(self):
        return len(self._b)

    def __contains__(self, k):
        return k in self._b

    def __getitem__(self, k):
        return self._b[k]

    def get(self, k, default=None):
        return self._b.get(k, default)


class AnimData:
    def __init__(self):
        self.action = None


class Rig:
    type = "ARMATURE"

    def __init__(self, name, bones):
        self.name = name
        self.mode = "OBJECT"
        self.pose = types.SimpleNamespace(bones=BoneCollection(bones))
        self.animation_data = None

    def animation_data_create(self):
        self.animation_data = AnimData()
        return self.animation_data

    def select_set(self, v):
        pass


class Scene:
    def __init__(self):
        self.frame_start = 1
        self.frame_end = 250
        self.render = types.SimpleNamespace(fps=24)

    def frame_set(self, f):
        pass


def make_rig():
    # персонаж смотрит в -Y, верх +Z, левая сторона = +X
    spec = [
        ("Hips",        V((0, 0, 1.0)),   V((0, 0, 1)),  0.15),
        ("Spine",       V((0, 0, 1.15)),  V((0, 0, 1)),  0.12),
        ("Spine1",      V((0, 0, 1.27)),  V((0, 0, 1)),  0.12),
        ("Spine2",      V((0, 0, 1.39)),  V((0, 0, 1)),  0.12),
        ("Neck",        V((0, 0, 1.51)),  V((0, 0, 1)),  0.08),
        ("Head",        V((0, 0, 1.59)),  V((0, 0, 1)),  0.18),
        ("LeftArm",     V((0.20, 0, 1.45)),  V((1, 0, 0)),  0.28),
        ("RightArm",    V((-0.20, 0, 1.45)), V((-1, 0, 0)), 0.28),
        ("LeftForeArm", V((0.48, 0, 1.45)),  V((1, 0, 0)),  0.26),
        ("RightForeArm", V((-0.48, 0, 1.45)), V((-1, 0, 0)), 0.26),
        ("LeftHand",    V((0.74, 0, 1.45)),  V((1, 0, 0)),  0.10),
        ("RightHand",   V((-0.74, 0, 1.45)), V((-1, 0, 0)), 0.10),
        ("LeftUpLeg",   V((0.10, 0, 0.95)),  V((0, 0, -1)), 0.45),
        ("RightUpLeg",  V((-0.10, 0, 0.95)), V((0, 0, -1)), 0.45),
        ("LeftLeg",     V((0.10, 0, 0.50)),  V((0, 0, -1)), 0.42),
        ("RightLeg",    V((-0.10, 0, 0.50)), V((0, 0, -1)), 0.42),
        ("LeftFoot",    V((0.10, 0, 0.08)),  V((0, -1, 0)), 0.12),
        ("RightFoot",   V((-0.10, 0, 0.08)), V((0, -1, 0)), 0.12),
    ]
    bones = [PoseBone(Bone(n, h, d, l)) for n, h, d, l in spec]
    return Rig("Armature", bones)


def install(bpy):
    sys.modules["bpy"] = bpy
    mu = types.ModuleType("mathutils")
    mu.Vector = V
    sys.modules["mathutils"] = mu


def build_bpy(rig):
    bpy = types.ModuleType("bpy")
    scene = Scene()
    ctx = types.SimpleNamespace()
    ctx.view_layer = types.SimpleNamespace(
        objects=types.SimpleNamespace(active=rig),
        update=lambda: None,
    )
    ctx.object = rig
    ctx.scene = scene
    ctx.preferences = types.SimpleNamespace(
        edit=types.SimpleNamespace(
            keyframe_new_interpolation_type="BEZIER",
            keyframe_new_handle_type="AUTO_CLAMPED",
        )
    )
    bpy.context = ctx
    bpy.data = types.SimpleNamespace(objects=types.SimpleNamespace(get=lambda n: rig if n == rig.name else None))
    ops = types.SimpleNamespace()

    def mode_set(mode="OBJECT"):
        rig.mode = mode

    ops.object = types.SimpleNamespace(mode_set=mode_set, select_all=lambda action=None: None)
    bpy.ops = ops
    bpy.path = types.SimpleNamespace(abspath=lambda p: p)
    return bpy


def run(path, rig):
    """Загружает скрипт как модуль, но БЕЗ автозапуска main() в конце файла."""
    del KEYS[:]
    install(build_bpy(rig))
    src = open(path, encoding="utf-8").read()
    assert src.rstrip().endswith("main()"), "скрипт должен заканчиваться вызовом main()"
    src = src.rstrip()[:-len("main()")]          # отрезаем автозапуск
    g = {"__name__": "__test__", "__file__": path}
    exec(compile(src, path, "exec"), g)
    return g


def main():
    path = "rom_mobility_test.py"
    rig = make_rig()

    # --- прогон с REPORT_ONLY, чтобы достать план -------------------------
    g = run(path, rig)
    g["REPORT_ONLY"] = True
    g["main"]()
    assert not KEYS, "REPORT_ONLY не должен ставить ключи"
    plan, missing = g["build_plan"](rig)
    assert not missing, f"не найдены кости: {missing}"

    maps = {}
    for item in plan:
        for b in item["bones"]:
            maps[b["name"]] = b["map"]

    def check(name, role, axis, sign):
        got_axis, got_sign = maps[name][role]
        assert got_axis == axis, f"{name}.{role}: ось {got_axis}, ждали {axis}"
        assert got_sign == sign, f"{name}.{role}: знак {got_sign}, ждали {sign}"

    # ось скрутки — всегда вдоль кости (локальная Y в этой модели)
    for name in maps:
        assert maps[name]["twist"][0] == 1, f"{name}: twist не по Y: {maps[name]['twist']}"

    check("LeftForeArm", "bend", 2, -1)
    check("RightForeArm", "bend", 2, +1)
    check("LeftLeg", "bend", 0, -1)
    check("RightLeg", "bend", 0, -1)
    check("LeftUpLeg", "bend", 0, +1)
    check("RightUpLeg", "bend", 0, +1)
    check("LeftUpLeg", "spread", 2, +1)
    check("RightUpLeg", "spread", 2, -1)
    check("LeftArm", "spread", 0, +1)
    check("RightArm", "spread", 0, +1)
    check("Head", "bend", 0, +1)

    # --- реальный прогон с ключами ---------------------------------------
    rig2 = make_rig()
    g2 = run(path, rig2)
    g2["main"]()
    scene = sys.modules["bpy"].context.scene

    assert KEYS, "ключи не созданы"
    per_channel = {}
    for bone, idx, frame, val in KEYS:
        per_channel.setdefault((bone, idx), []).append((frame, val))

    for (bone, idx), pts in per_channel.items():
        pts.sort()
        assert pts[0][1] == 0.0, f"{bone}[{idx}] начинается не с нуля: {pts[0]}"
        assert pts[-1][1] == 0.0, f"{bone}[{idx}] не вернулся в ноль: {pts[-1]}"
        assert len({f for f, _ in pts}) == len(pts), f"{bone}[{idx}] дубли кадров"
        for f, v in pts:
            assert scene.frame_start <= f <= scene.frame_end, \
                f"{bone}[{idx}] кадр {f} вне {scene.frame_start}..{scene.frame_end}"

    # амплитуды не выходят за диапазоны ролей (с учётом знака оси)
    role_of = {}
    for item in plan:
        for b in item["bones"]:
            for role in ("bend", "spread", "twist"):
                if role in item["roles"]:
                    axis, sign = b["map"][role]
                    lo, hi = item["roles"][role]
                    role_of[(b["name"], axis)] = (role, (sign * lo, sign * hi))

    for (bone, idx), pts in per_channel.items():
        role, (lo, hi) = role_of[(bone, idx)]
        for f, v in pts:
            deg = math.degrees(v)
            assert min(lo, hi) - 0.01 <= deg <= max(lo, hi) + 0.01, \
                f"{bone}.{role}: {deg:.1f}° вне {lo}..{hi}"
        # крайние точки действительно достигаются
        assert max(abs(math.degrees(v)) for _, v in pts) >= 0.95 * max(abs(lo), abs(hi)) - 0.01, \
            f"{bone}.{role}: амплитуда не выбрана полностью"

    # последний кадр всех костей совпадает с frame_end
    last = max(f for _, _, f, _ in KEYS)
    assert last == scene.frame_end, f"последний ключ {last} != frame_end {scene.frame_end}"

    # соседние суставы не накладываются: у каждого сустава свой диапазон кадров
    spans = []
    for item in plan:
        frames = [f for bone in item["bones"] for (bn, _, f, _) in KEYS if bn == bone["name"]]
        spans.append((min(frames), max(frames)))
    spans.sort()
    for (a0, a1), (b0, b1) in zip(spans, spans[1:]):
        assert b0 > a1, f"наложение суставов: {a0}-{a1} и {b0}-{b1}"

    print("OK: осей и знаков проверено", len(maps), "костей")
    print("OK: ключей", len(KEYS), "| каналов", len(per_channel),
          "| кадры", scene.frame_start, "-", scene.frame_end,
          f"({(scene.frame_end - scene.frame_start + 1) / 30:.1f} с)")
    print("OK: каждая кость стартует и заканчивает нулём, диапазоны не превышены")


if __name__ == "__main__":
    main()
