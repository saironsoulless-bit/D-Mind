"""
Анализ GLB-модели Roxy: скелет, анимации, материалы.
Запуск: python analyze_glb.py <path-to.glb>
"""
import sys, json, struct, os
from collections import OrderedDict

def load_glb(path):
    with open(path, 'rb') as f:
        data = f.read()
    magic, version, length = struct.unpack_from('<III', data, 0)
    assert magic == 0x46546C67, "not a GLB"
    off = 12
    chunks = []
    while off < length:
        clen, ctype = struct.unpack_from('<II', data, off)
        off += 8
        chunks.append((ctype, data[off:off+clen]))
        off += clen
    j = None
    binbuf = None
    for ctype, payload in chunks:
        if ctype == 0x4E4F534A:
            j = json.loads(payload.decode('utf-8'))
        elif ctype == 0x004E4942:
            binbuf = payload
    return j, binbuf

def main():
    path = sys.argv[1] if len(sys.argv) > 1 else r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
    g, binbuf = load_glb(path)

    print("=" * 70)
    print("GLB:", os.path.basename(path))
    print("=" * 70)

    asset = g.get('asset', {})
    print(f"generator: {asset.get('generator')}  version: {asset.get('version')}")

    nodes = g.get('nodes', [])
    meshes = g.get('meshes', [])
    skins = g.get('skins', [])
    anims = g.get('animations', [])
    mats = g.get('materials', [])
    imgs = g.get('images', [])

    print(f"\nСчётчики: nodes={len(nodes)} meshes={len(meshes)} skins={len(skins)} "
          f"animations={len(anims)} materials={len(mats)} images={len(imgs)}")

    # --- скелет ---
    print("\n--- SKINS ---")
    for si, sk in enumerate(skins):
        joints = sk.get('joints', [])
        print(f"skin[{si}] name={sk.get('name')} joints={len(joints)} skeleton_root={sk.get('skeleton')}")
        names = [nodes[j].get('name', f'node{j}') for j in joints]
        print("  joints:", ", ".join(names[:80]))
        if len(names) > 80:
            print(f"  ... и ещё {len(names)-80}")

    # --- иерархия узлов (первые уровни) ---
    print("\n--- ИЕРАРХИЯ (глубина <= 4) ---")
    children_of = {}
    has_parent = set()
    for i, n in enumerate(nodes):
        for c in n.get('children', []):
            children_of.setdefault(i, []).append(c)
            has_parent.add(c)

    def walk(i, depth):
        n = nodes[i]
        nm = n.get('name', f'node{i}')
        extra = []
        if 'mesh' in n: extra.append(f"mesh={n['mesh']}")
        if 'skin' in n: extra.append(f"skin={n['skin']}")
        if 'translation' in n: extra.append("T")
        if 'rotation' in n: extra.append("R")
        if 'scale' in n: extra.append("S")
        print("  " * depth + f"[{i}] {nm} " + " ".join(extra))
        if depth < 4:
            for c in children_of.get(i, []):
                walk(c, depth + 1)

    roots = [i for i in range(len(nodes)) if i not in has_parent]
    for r in roots:
        walk(r, 0)

    # --- анимации ---
    print("\n--- АНИМАЦИИ ---")
    accs = g.get('accessors', [])
    for ai, a in enumerate(anims):
        name = a.get('name', f'anim{ai}')
        chans = a.get('channels', [])
        samplers = a.get('samplers', [])
        # длительность
        dur = 0.0
        for s in samplers:
            inp = s.get('input')
            if inp is not None and inp < len(accs):
                mx = accs[inp].get('max')
                if mx:
                    dur = max(dur, float(mx[0]))
        targets = set()
        for c in chans:
            t = c.get('target', {})
            ni = t.get('node')
            if ni is not None and ni < len(nodes):
                targets.add(nodes[ni].get('name', f'node{ni}'))
        print(f"  [{ai:02d}] {name!r:42s} dur={dur:6.2f}s channels={len(chans):4d} "
              f"samplers={len(samplers):4d} bones={len(targets)}")

    # --- материалы ---
    print("\n--- МАТЕРИАЛЫ ---")
    for mi, m in enumerate(mats):
        pbr = m.get('pbrMetallicRoughness', {})
        print(f"  [{mi}] {m.get('name')!r} baseColorFactor={pbr.get('baseColorFactor')} "
              f"baseColorTexture={pbr.get('baseColorTexture')}")

    print("\n--- IMAGES ---")
    for ii, im in enumerate(imgs):
        print(f"  [{ii}] name={im.get('name')!r} mime={im.get('mimeType')} "
              f"uri={im.get('uri')} bufferView={im.get('bufferView')}")

    # --- меши ---
    print("\n--- MESHES ---")
    for mi, me in enumerate(meshes):
        prims = me.get('primitives', [])
        print(f"  [{mi}] {me.get('name')!r} primitives={len(prims)}")

    # --- сохранить полный дамп ---
    out = os.path.splitext(path)[0] + ".report.json"
    with open(out, 'w', encoding='utf-8') as f:
        json.dump({
            "nodes": [{"i": i, "name": n.get("name"), "children": n.get("children"),
                       "mesh": n.get("mesh"), "skin": n.get("skin")} for i, n in enumerate(nodes)],
            "animations": [{"name": a.get("name"), "channels": len(a.get("channels", []))} for a in anims],
            "skins": [{"name": s.get("name"), "joints": len(s.get("joints", []))} for s in skins],
        }, f, ensure_ascii=False, indent=1)
    print(f"\nПолный отчёт: {out}")

if __name__ == "__main__":
    main()
