"""mesh_inertia.py — масса/ЦМ/инерция 21 кости Roxy по мешам RagdollColliders (Unity YAML .asset).

Масса — из inventory (сумма 96.74 кг). Меш → объём, ЦМ, тензор инерции относительно ЦМ
(тетраэдральная формула). Плотность = масса / объём (однородная).
Координаты меша — в локальном фрейме кости, в единицах 1/29.2734 м (масштаб скелета).
"""
import os, re
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
RAG = os.path.join(os.path.dirname(os.path.dirname(HERE)), "Unity", "RoxyProject", "Assets", "RagdollColliders")
SCALE = 29.2734

# 21 кость -> имя файла меша (без .asset)
MESH_OF = {"Hips": "Hips", "Spine": "Spine", "Chest": "Chest", "Neck": "Neck", "Head": "Head",
           "Left Shoulder": "Left_Shoulder", "Left Arm": "Left_Arm", "Left Elbow": "Left_Elbow", "Left Hand": "Left_Hand",
           "Right Shoulder": "Right_Shoulder", "Right Arm": "Right_Arm", "Right Elbow": "Right_Elbow", "Right Hand": "Right_Hand",
           "Left leg": "Left_leg", "Left Knee": "Left_Knee", "Left Foot": "Left_Foot", "Left Toe": "Left_Toe",
           "Right leg": "Right_leg", "Right Knee": "Right_Knee", "Right Foot": "Right_Foot", "Right Toe": "Right_Toe"}


def parse_mesh(path):
    txt = open(path, encoding="utf-8", errors="replace").read()
    m = re.search(r"m_VertexCount:\s*(\d+)", txt); nv = int(m.group(1))
    m = re.search(r"m_DataSize:\s*(\d+)", txt); ds = int(m.group(1))
    m = re.search(r"_typelessdata:\s*([0-9a-fA-F]+)", txt); hx = m.group(1)
    raw = bytes.fromhex(hx)
    # stride from DataSize / VertexCount
    nf = ds // 4 // max(1, nv)   # floats per vertex
    v = np.frombuffer(raw[:nv * nf * 4], dtype=np.float32).reshape(nv, nf)[:, :3].astype(np.float64)
    m = re.search(r"m_IndexBuffer:\s*([0-9a-fA-F]+)", txt)
    idx = np.frombuffer(bytes.fromhex(m.group(1)), dtype=np.uint16).astype(np.int64)
    # index format 0 = 16-bit; if 32-bit handled by size check
    if idx.max() >= nv:
        idx = np.frombuffer(bytes.fromhex(m.group(1)), dtype=np.uint32).astype(np.int64)
    faces = idx[: (len(idx) // 3) * 3].reshape(-1, 3)
    return v, faces


def inertia_of_mesh(v, faces, mass):
    """Возвращает (com, I 3x3 about com, volume). v in mesh local units (уже в метрах)."""
    v0 = np.zeros(3)
    # tets (0, a, b, c)
    a = v[faces[:, 0]]; b = v[faces[:, 1]]; c = v[faces[:, 2]]
    vol6 = np.einsum("ij,ij->i", a, np.cross(b, c))
    V = vol6.sum() / 6.0
    if abs(V) < 1e-12:
        return np.zeros(3), np.zeros((3, 3)), 0.0
    # signed volume: flip if negative
    if V < 0:
        vol6 = -vol6; V = -V
    # centroid: tet centroid = (v0+a+b+c)/4
    tet_c = (a + b + c) / 4.0
    com = (tet_c * vol6[:, None]).sum(0) / vol6.sum()
    # inertia of a tetrahedron about its centroid (unit density): I = m/20 * (sum of ...) — use covariance of simplex
    # Second moment cov: for simplex with vertices p0..p3, integral x x^T / V = (sum_i p_i p_i^T + (sum p_i)(sum p_i)^T)/20
    p = [np.zeros(3), a, b, c] if False else None
    # vectorized: S = a+b+c (p0=0), M1 = outer sums
    S = a + b + c
    cov = (np.einsum("ij,ik->ijk", a, a) + np.einsum("ij,ik->ijk", b, b) + np.einsum("ij,ik->ijk", c, c)
           + np.einsum("ij,ik->ijk", S, S)) / 20.0
    # about origin of each tet weighted by vol: total second moment
    M2 = (cov * vol6[:, None, None]).sum(0)
    # about com: subtract vol*com com^T
    M2c = M2 - (vol6.sum() * np.outer(com, com))
    # inertia tensor = trace(M2c) I - M2c  (unit density)
    tr = np.trace(M2c)
    I_unit = tr * np.eye(3) - M2c
    rho = mass / V
    return com, I_unit * rho, V


def compute_all():
    inv = json.load(open(os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(HERE))), "Anatomy_RAN30", "inventory.json"), encoding="utf-8"))
    masses = {r["name"]: r.get("mass") for r in inv["rows"]}
    out = {}
    for bone, fn in MESH_OF.items():
        path = os.path.join(RAG, fn + ".asset")
        v, faces = parse_mesh(path)
        v = v * SCALE
        m = masses[bone]
        com, I, V = inertia_of_mesh(v, faces, m)
        out[bone] = {"mass": float(m), "com": com.tolist(), "inertia": I.tolist(), "volume_m3": float(V),
                     "density": float(m / V) if V else 0.0}
    json.dump({"scale": SCALE, "bones": out}, open(os.path.join(HERE, "mesh_inertia_21.json"), "w", encoding="utf-8"), indent=1)
    print("ok", len(out), "mass sum", round(sum(x["mass"] for x in out.values()), 2))
    return out


if __name__ == "__main__":
    import json
    compute_all()
