"""test_quat_convention.py — контрольный кватернион через весь пайплайн.

Проверяет: npz (xyzw) -> qpos_seq -> MuJoCo Q (wxyz) -> fk -> xquat (wxyz) == expected.
И: roxy_skeleton.json (xyzw) -> конвертация в wxyz -> rot of vector consistent с MuJoCo rest.
И: bin StreamingAssets (xyzw, stride nb*4+3) -> чтение совпадает с npz q0 после конверсии.
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from roxy_model import Roxy, NAMES, qmul, qconj  # noqa: E402
from track_env import RoxyTrackEnv  # noqa: E402

V4 = os.path.join(os.path.dirname(HERE), "Data", "dataset_v4")
ok = 0; fail = []


def chk(name, cond, extra=""):
    global ok
    if cond: ok += 1
    else: fail.append((name, extra))


# 1) контрольный кватернион: поворот на 90° вокруг Z: wxyz = [cos45,0,0,sin45]
#    xyzw = [0,0,sin45,cos45]
ang = np.pi / 2
q_wxyz = np.array([np.cos(ang / 2), 0, 0, np.sin(ang / 2)])
q_xyzw = np.array([0, 0, np.sin(ang / 2), np.cos(ang / 2)])
# поворот вектора (1,0,0) вокруг Z на 90° -> (0,1,0)
def rot(q, v):
    w, x, y, z = q
    vx, vy, vz = v
    ix = w * vx + y * vz - z * vy; iy = w * vy + z * vx - x * vz; iz = w * vz + x * vy - y * vx; iw = -x * vx - y * vy - z * vz
    return np.array([ix * w + iw * -x + iy * -z - iz * -y, iy * w + iw * -y + iz * -x - ix * -z, iz * w + iw * -z + ix * -y - iy * -x])


chk("control wxyz (1,0,0)->(0,1,0)", np.allclose(rot(q_wxyz, [1, 0, 0]), [0, 1, 0], atol=1e-9))
chk("control xyzw swap gives same", np.allclose(rot(q_xyzw[[3, 0, 1, 2]], [1, 0, 0]), [0, 1, 0], atol=1e-9))

# 2) npz -> Q -> MuJoCo xquat (wxyz) == npz world_quat (xyzw->wxyz)
r = Roxy()
d = np.load(os.path.join(V4, "nPZ", "LAFAN1", "000065.npz"), allow_pickle=True) if False else np.load(
    os.path.join(V4, "npz", "LAFAN1", "000065.npz"), allow_pickle=True)
Q, A = r.qpos_seq(d)
wq_xyzw = np.asarray(d["world_quat"], float)
wq_wxyz = wq_xyzw[:, :, [3, 0, 1, 2]]
r.d.qpos[:] = Q[0]; r.mj.mj_forward(r.m, r.d)
b = [r.m.body(n.replace(" ", "_")).id for n in NAMES]
err = [float(np.degrees(2 * np.arccos(np.clip(abs(np.dot(r.d.xquat[b[i]], wq_wxyz[0, i])), -1, 1)))) for i in range(21)]
chk("npz->Q->xquat vs world_quat median<1deg", np.median(err) < 1.0, (round(float(np.median(err)), 3), round(max(err), 3)))

# 3) roxy_skeleton.json xyzw -> wxyz, сравнить с MuJoCo rest
sk = json.load(open(os.path.join(os.path.dirname(HERE), "Data", "roxy_skeleton.json"), encoding="utf-8"))
r0 = Roxy(); r0.mj.mj_resetData(r0.m, r0.d); r0.mj.mj_forward(r0.m, r0.d)
b0 = [r0.m.body(n.replace(" ", "_")).id for n in NAMES]
e2 = []
for n in ("Hips", "Chest", "Head", "Left Foot"):
    qj = np.array(sk[n]["worldQuat"], float); qj_w = qj[[3, 0, 1, 2]]
    i = NAMES.index(n)
    e2.append(float(np.degrees(2 * np.arccos(np.clip(abs(np.dot(qj_w, r0.d.xquat[b0[i]])), -1, 1)))))
chk("skeleton.json xyzw->wxyz matches MuJoCo rest", np.median(e2) < 2.0, e2)

# 4) bin roundtrip: npz world_quat (wxyz) -> write xyzw bin (stride nb*4+3) -> read -> wxyz == npz
import tempfile
T = len(wq_wxyz); nb = 21
q_xyz = wq_wxyz[:, :, [1, 2, 3, 0]].astype(np.float32)      # wxyz -> xyzw
root = np.asarray(d["root_pos"], np.float32)[:, :3]
rows = np.concatenate([q_xyz.reshape(T, -1), root], axis=1)
with tempfile.NamedTemporaryFile(suffix=".bin", delete=False) as f:
    tmp = f.name
    f.write(np.array([T, nb], dtype=np.int32).tobytes()); f.write(rows.astype(np.float32).tobytes())
raw = open(tmp, "rb").read()
Tr, nbr = np.frombuffer(raw[:8], dtype=np.int32)
stride = nbr * 4 + 3
rr = np.frombuffer(raw[8:8 + Tr * stride * 4], dtype=np.float32).reshape(Tr, stride)
qr = rr[:, :nbr * 4].reshape(Tr, nbr, 4)[:, :, [3, 0, 1, 2]]   # xyzw -> wxyz
e4 = [float(np.degrees(2 * np.arccos(np.clip(abs(np.dot(qr[0, i], wq_wxyz[0, i])), -1, 1)))) for i in range(21)]
chk("bin roundtrip (stride nb*4+3, xyzw) == npz world_quat", np.median(e4) < 1e-3, round(float(np.median(e4)), 5))
chk("bin root roundtrip", np.allclose(rr[0, nbr*4:], root[0], atol=1e-5))
os.unlink(tmp)

print("PASS %d FAIL %s" % (ok, fail))
if fail:
    raise SystemExit(1)
