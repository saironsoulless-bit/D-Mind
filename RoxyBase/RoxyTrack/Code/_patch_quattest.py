p="test_quat_convention.py"
s=open(p,encoding="utf-8").read()
old=s[s.index("# 4) bin StreamingAssets"):s.index('print("PASS %d FAIL %s" % (ok, fail))')]
new = '''# 4) bin roundtrip: npz world_quat (wxyz) -> write xyzw bin (stride nb*4+3) -> read -> wxyz == npz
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

'''
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("roundtrip test")
