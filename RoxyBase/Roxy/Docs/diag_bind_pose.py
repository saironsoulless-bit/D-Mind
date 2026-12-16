"""
ТОЧНАЯ причина поломки GLB в Blender.

При скиннинге в rest-позе матрица деформации каждой кости:
    skin_matrix = joint_world_matrix @ inverse_bind_matrix

Если rest-поза совпадает с bind-позой, skin_matrix == identity
и меш остаётся НЕДЕФОРМИРОВАННЫМ (в bind-позе).
Если не совпадает — меш деформируется в rest-позе => «ломается».

Проверяем отклонение skin_matrix от identity для всех джойнтов.
"""
import json
import struct
import math

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"


def load_glb(path):
    with open(path, 'rb') as f:
        data = f.read()
    magic, version, length = struct.unpack_from('<III', data, 0)
    off = 12
    js, binbuf = None, None
    while off < length:
        clen, ctype = struct.unpack_from('<II', data, off)
        off += 8
        payload = data[off:off + clen]
        if ctype == 0x4E4F534A:
            js = json.loads(payload.decode('utf-8'))
        elif ctype == 0x004E4942:
            binbuf = payload
        off += clen
    return js, binbuf


def read_mat4(g, binbuf, idx):
    acc = g['accessors'][idx]
    bv = g['bufferViews'][acc['bufferView']]
    base = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
    stride = bv.get('byteStride') or 64
    out = []
    for i in range(acc['count']):
        o = base + i * stride
        vals = struct.unpack_from('<' + 'f' * 16, binbuf, o)
        out.append(vals)
    return out


def mat_from_trs(t, r, s):
    """4x4 из translation/rotation(quat xyzw)/scale, column-major как в glTF."""
    tx, ty, tz = t
    qx, qy, qz, qw = r
    sx, sy, sz = s

    x2, y2, z2 = qx + qx, qy + qy, qz + qz
    xx, xy, xz = qx * x2, qx * y2, qx * z2
    yy, yz, zz = qy * y2, qy * z2, qz * z2
    wx, wy, wz = qw * x2, qw * y2, qw * z2

    m = [
        (1 - (yy + zz)) * sx, (xy + wz) * sx, (xz - wy) * sx, 0.0,
        (xy - wz) * sy, (1 - (xx + zz)) * sy, (yz + wx) * sy, 0.0,
        (xz + wy) * sz, (yz - wx) * sz, (1 - (xx + yy)) * sz, 0.0,
        tx, ty, tz, 1.0,
    ]
    return m


def mat_mul(a, b):
    """a @ b для column-major 4x4."""
    out = [0.0] * 16
    for c in range(4):
        for r in range(4):
            s = 0.0
            for k in range(4):
                s += a[k * 4 + r] * b[c * 4 + k]
            out[c * 4 + r] = s
    return out


def identity_dev(m):
    """Насколько матрица отличается от identity (макс. модуль разности)."""
    ident = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]
    return max(abs(m[i] - ident[i]) for i in range(16))


def main():
    g, binbuf = load_glb(GLB)
    nodes = g['nodes']
    skin = g['skins'][0]
    joints = skin['joints']
    ibms = read_mat4(g, binbuf, skin['inverseBindMatrices'])

    parent_of = {}
    for i, n in enumerate(nodes):
        for c in n.get('children', []):
            parent_of[c] = i

    def world_matrix(i, depth=0):
        n = nodes[i]
        local = mat_from_trs(
            n.get('translation', [0, 0, 0]),
            n.get('rotation', [0, 0, 0, 1]),
            n.get('scale', [1, 1, 1]))
        if i in parent_of and depth < 64:
            return mat_mul(world_matrix(parent_of[i], depth + 1), local)
        return local

    print("=" * 78)
    print("ПРОВЕРКА: rest-поза против bind-позы")
    print("=" * 78)
    print(f"{'кость':36s} {'отклонение skin_matrix от identity':>36s}")

    devs = []
    for k, j in enumerate(joints):
        wm = world_matrix(j)
        sm = mat_mul(wm, list(ibms[k]))
        d = identity_dev(sm)
        devs.append((nodes[j].get('name', '?'), d, k))

    devs.sort(key=lambda x: -x[1])
    for name, d, k in devs[:15]:
        flag = "  <-- ЛОМАЕТ" if d > 0.05 else ""
        print(f"{name[:36]:36s} {d:36.6f}{flag}")

    print(f"\nВсего джойнтов: {len(devs)}")
    bad = [x for x in devs if x[1] > 0.05]
    print(f"С отклонением > 0.05: {len(bad)}")
    print(f"Максимальное отклонение: {devs[0][1]:.6f} ({devs[0][0]})")
    print(f"Среднее отклонение: {sum(x[1] for x in devs)/len(devs):.6f}")

    # также проверим корневые/служебные кости
    print("\n--- крупные служебные кости (длина 116) ---")
    for name, d, k in devs:
        if 'World' in name or 'tracking' in name or 'Jumpscare' in name:
            print(f"{name[:44]:44s} dev={d:.6f}")

    print("\n" + "=" * 78)
    if len(bad) > len(devs) * 0.3:
        print("ВЕРДИКТ: rest-поза НЕ совпадает с bind-позой.")
        print("При открытии в Blender меш деформируется уже без анимации.")
    else:
        print("ВЕРДИКТ: rest-поза совпадает с bind-позой.")
        print("Меш в rest-позе должен выглядеть нормально.")


main()
