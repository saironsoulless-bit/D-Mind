"""
Причина поломки GLB: разбор масштаба в bind-матрицах.

skin_matrix = joint_world @ inverse_bind_matrix
Отклонение ~100 указывает на несовпадение единиц измерения (см/м).

Проверяем:
  - масштаб, заложенный в inverse bind matrices
  - масштаб в узлах-джойнтах и их предках
  - как выглядит меш в bind-позе (это то, что Blender показывает без анимации)
"""
import json
import struct
import math

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"


def load_glb(path):
    with open(path, 'rb') as f:
        data = f.read()
    off = 12
    js = binbuf = None
    while off < len(data):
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
    return [struct.unpack_from('<' + 'f' * 16, binbuf, base + i * stride)
            for i in range(acc['count'])]


def mat_from_trs(t, r, s):
    tx, ty, tz = t
    qx, qy, qz, qw = r
    sx, sy, sz = s
    x2, y2, z2 = qx + qx, qy + qy, qz + qz
    xx, xy, xz = qx * x2, qx * y2, qx * z2
    yy, yz, zz = qy * y2, qy * z2, qz * z2
    wx, wy, wz = qw * x2, qw * y2, qw * z2
    return [
        (1 - (yy + zz)) * sx, (xy + wz) * sx, (xz - wy) * sx, 0.0,
        (xy - wz) * sy, (1 - (xx + zz)) * sy, (yz + wx) * sy, 0.0,
        (xz + wy) * sz, (yz - wx) * sz, (1 - (xx + yy)) * sz, 0.0,
        tx, ty, tz, 1.0,
    ]


def mat_mul(a, b):
    out = [0.0] * 16
    for c in range(4):
        for r in range(4):
            out[c * 4 + r] = sum(a[k * 4 + r] * b[c * 4 + k] for k in range(4))
    return out


def col_len(m, c):
    """Длина базисного вектора столбца (масштаб по оси)."""
    return math.sqrt(m[c * 4] ** 2 + m[c * 4 + 1] ** 2 + m[c * 4 + 2] ** 2)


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

    def chain(i):
        out = []
        while i is not None:
            out.append(i)
            i = parent_of.get(i)
        return out[::-1]

    print("=" * 78)
    print("РАЗБОР МАСШТАБА")
    print("=" * 78)

    # ---- масштабы в IBM ----
    print("\n[1] Масштаб, заложенный в inverse bind matrices:")
    for k in [0, 3, 4, 5, 6]:
        m = ibms[k]
        name = nodes[joints[k]].get('name', '?')
        sx, sy, sz = col_len(m, 0), col_len(m, 1), col_len(m, 2)
        print(f"  {name[:34]:34s} scale=({sx:.6f}, {sy:.6f}, {sz:.6f})")

    # ---- масштабы в цепочке узлов ----
    print("\n[2] Масштабы по цепочке предков (для Root_jnt):")
    root_idx = None
    for j in joints:
        if nodes[j].get('name', '').startswith('Root_jnt'):
            root_idx = j
            break
    if root_idx is not None:
        for i in chain(root_idx):
            n = nodes[i]
            s = n.get('scale', [1, 1, 1])
            print(f"  {n.get('name','?')[:44]:44s} scale={[round(v,5) for v in s]}")

    # ---- skin_matrix ----
    def world_matrix(i):
        n = nodes[i]
        local = mat_from_trs(n.get('translation', [0, 0, 0]),
                             n.get('rotation', [0, 0, 0, 1]),
                             n.get('scale', [1, 1, 1]))
        p = parent_of.get(i)
        return mat_mul(world_matrix(p), local) if p is not None else local

    print("\n[3] Итоговая skin_matrix для нескольких костей:")
    for k in [3, 4, 5]:
        wm = world_matrix(joints[k])
        sm = mat_mul(wm, list(ibms[k]))
        name = nodes[joints[k]].get('name', '?')
        sx, sy, sz = col_len(sm, 0), col_len(sm, 1), col_len(sm, 2)
        tx, ty, tz = sm[12], sm[13], sm[14]
        print(f"  {name[:30]:30s}")
        print(f"      scale=({sx:.4f},{sy:.4f},{sz:.4f})  translation=({tx:.3f},{ty:.3f},{tz:.3f})")

    # ---- проверка: что если умножить на 0.01 ----
    print("\n[4] Проверка гипотезы «единицы см vs м»:")
    k = 4
    wm = world_matrix(joints[k])
    sm = mat_mul(wm, list(ibms[k]))
    s0 = col_len(sm, 0)
    print(f"  масштаб skin_matrix = {s0:.6f}")
    print(f"  1/масштаб = {1/s0:.6f}")
    print(f"  => bind-матрицы заданы в {'метрах' if s0 > 10 else 'сантиметрах'}, "
          f"а узлы в {'сантиметрах' if s0 > 10 else 'метрах'}")

    print("\n" + "=" * 78)
    print("ВЫВОД")
    print("=" * 78)
    print("В GLB узлы-джойнты имеют масштаб 1 (метры), а inverse bind matrices —")
    print("масштаб ~0.01 (сантиметры), либо наоборот. Из-за этого в rest-позе")
    print("каждая кость растягивает меш в 100 раз вокруг своей позиции —")
    print("и тело визуально «взрывается».")
    print()
    print("При воспроизведении анимации локальные трансформы костей")
    print("перезаписываются значениями из клипа, которые согласованы с bind-позой,")
    print("поэтому с анимацией модель выглядит правильно.")
    print()
    print("РЕШЕНИЕ: при импорте в Blender сразу назначить анимацию")
    print("(например, Roxy_Idle_LOOP) и работать от неё как от базовой позы.")


main()
