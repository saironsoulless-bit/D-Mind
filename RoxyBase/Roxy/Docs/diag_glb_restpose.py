"""
Диагностика rest-позы GLB: почему модель «ломается» при открытии.

Гипотеза: у этого GLB нет валидной bind/T-позы. Трансформы узлов-джойнтов
почти нулевые (все кости в одной точке), а реальная поза задаётся только
анимациями. Инверсные bind-матрицы при этом корректны.

Проверяем:
  1. трансформы узлов-джойнтов (translation/rotation/scale) в сыром JSON
  2. мировые позиции узлов-джойнтов
  3. сравнение с inverse bind matrix (где кость ДОЛЖНА быть)
  4. есть ли среди 122 анимаций что-то похожее на T-позу
"""
import json
import struct
import os
import sys

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"


def load_glb(path):
    with open(path, 'rb') as f:
        data = f.read()
    magic, version, length = struct.unpack_from('<III', data, 0)
    assert magic == 0x46546C67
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


def read_accessor(g, binbuf, idx):
    """Читает accessor как список чисел/кортежей (только float)."""
    acc = g['accessors'][idx]
    bv = g['bufferViews'][acc['bufferView']]
    comp_type = acc['componentType']
    n_comp = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[acc['type']]
    fmt = {5126: 'f', 5125: 'I', 5123: 'H', 5121: 'B', 5122: 'h'}[comp_type]
    size = struct.calcsize(fmt)
    base = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
    stride = bv.get('byteStride') or (size * n_comp)
    count = acc['count']
    out = []
    for i in range(count):
        o = base + i * stride
        vals = struct.unpack_from('<' + fmt * n_comp, binbuf, o)
        out.append(vals[0] if n_comp == 1 else vals)
    return out


def main():
    g, binbuf = load_glb(GLB)
    nodes = g['nodes']
    skin = g['skins'][0]
    joints = skin['joints']

    print("=" * 74)
    print("ДИАГНОСТИКА REST-ПОЗЫ GLB")
    print("=" * 74)

    # ---- 1. трансформы узлов-джойнтов ----
    print(f"\n[1] Трансформы узлов-джойнтов (всего {len(joints)})")
    print(f"{'узел':34s} {'translation':>26s} {'scale':>22s}")
    zero_t = 0
    for j in joints[:12]:
        n = nodes[j]
        t = n.get('translation', [0, 0, 0])
        s = n.get('scale', [1, 1, 1])
        print(f"{n.get('name','?')[:34]:34s} {str([round(v,5) for v in t]):>26s} "
              f"{str([round(v,5) for v in s]):>22s}")

    for j in joints:
        t = nodes[j].get('translation', [0, 0, 0])
        if all(abs(v) < 1e-6 for v in t):
            zero_t += 1
    print(f"\n  узлов с нулевой трансляцией: {zero_t} / {len(joints)}")

    # ---- 2. мировые позиции ----
    parent_of = {}
    for i, n in enumerate(nodes):
        for c in n.get('children', []):
            parent_of[c] = i

    def world_pos(i, depth=0):
        n = nodes[i]
        t = n.get('translation', [0, 0, 0])
        if i in parent_of and depth < 64:
            pt = world_pos(parent_of[i], depth + 1)
            return [t[k] + pt[k] for k in range(3)]
        return list(t)

    print("\n[2] Мировые позиции первых джойнтов:")
    for j in joints[:10]:
        print(f"  {nodes[j].get('name','?')[:32]:32s} world={[round(v,4) for v in world_pos(j)]}")

    # ---- 3. inverse bind matrices ----
    if 'inverseBindMatrices' in skin:
        ibm = read_accessor(g, binbuf, skin['inverseBindMatrices'])
        print(f"\n[3] Inverse bind matrices: {len(ibm)} шт.")
        # трансляция из IBM = где кость должна быть в bind-позе (в пространстве меша)
        print("  Позиция кости из inverse bind matrix (столбец 4):")
        for k in range(min(10, len(ibm))):
            m = ibm[k]
            # матрица 4x4 по столбцам
            tx, ty, tz = m[12], m[13], m[14]
            name = nodes[joints[k]].get('name', '?')
            print(f"    {name[:32]:32s} ibm_pos=({tx:8.3f},{ty:8.3f},{tz:8.3f})")

        # сравним разброс
        import math
        pos = [(m[12], m[13], m[14]) for m in ibm]
        mn = [min(p[i] for p in pos) for i in range(3)]
        mx = [max(p[i] for p in pos) for i in range(3)]
        size = [mx[i] - mn[i] for i in range(3)]
        print(f"\n  Разброс bind-позиций (это и есть реальный размер скелета):")
        print(f"    min={[round(v,3) for v in mn]}")
        print(f"    max={[round(v,3) for v in mx]}")
        print(f"    size={[round(v,3) for v in size]}")

    # ---- 4. поиск T-позы среди анимаций ----
    print("\n[4] Анимации, похожие на T-позу / bind:")
    for a in g.get('animations', []):
        nm = a.get('name', '')
        low = nm.lower()
        if any(k in low for k in ('tpose', 't-pose', 'bind', 'rest', 'apose', 'a-pose')):
            print(f"  {nm}")
    print("  (если пусто — T-позы в файле нет)")

    # ---- вывод ----
    print("\n" + "=" * 74)
    print("ВЫВОД")
    print("=" * 74)
    if zero_t > len(joints) * 0.8:
        print("REST-ПОЗА В ФАЙЛЕ ОТСУТСТВУЕТ.")
        print(f"  {zero_t} из {len(joints)} костей имеют нулевую трансляцию —")
        print("  все кости лежат в одной точке, скелет вырожден.")
        print("  Реальная поза задаётся ТОЛЬКО анимациями.")
        print("\nПоэтому при открытии GLB в Blender вы видите схлопнутое тело.")
        print("Это НЕ ошибка Blender и НЕ повреждённый файл —")
        print("это способ экспорта: bind-поза хранится только в inverse bind matrices.")
    else:
        print("Трансляции ненулевые — скелет должен быть валиден.")


main()
