p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\test_reward_track.py"
s=open(p,encoding="utf-8").read()
add = '''
# --- критерии ТЗ (численно) ---
for mm in (1.0, 1.2):
    bp = p0.copy(); bp[:, 1] = mm
    cb = R.components(bp, p0, q0, q0, 30.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)
    tb = R.total(cb)
    chk("TREND: MPJPE=%.1f -> total<0.25" % mm, tb < 0.25, round(tb, 4))
bp = p0.copy(); bp[:, 1] = 0.1
cb = R.components(bp, p0, q0, q0, 10.0, [0.02, 0.02], np.zeros(48), np.zeros(48), v0, v0)
tb = R.total(cb)
chk("TREND: MPJPE=0.1 -> total>0.7", tb > 0.7, round(tb, 4))
print("reward at MPJPE 0.1: %.3f ; at 1.0: %.3f ; at 1.2: %.3f" % (
    R.total(R.components(np.stack([np.array([0,0.1,0])]*21), p0, q0, q0, 10.0, [0.02,0.02], np.zeros(48), np.zeros(48), v0, v0)),
    R.total(R.components(np.stack([np.array([0,1.0,0])]*21), p0, q0, q0, 30.0, [0,0], np.zeros(48), np.zeros(48), v0, v0)),
    R.total(R.components(np.stack([np.array([0,1.2,0])]*21), p0, q0, q0, 30.0, [0,0], np.zeros(48), np.zeros(48), v0, v0))))
'''
s=s.replace('print("PASS %d / %d" % (ok, ok + len(fail)))', add + '\nprint("PASS %d / %d" % (ok, ok + len(fail)))')
open(p,"w",encoding="utf-8").write(s); print("criteria tests added")
