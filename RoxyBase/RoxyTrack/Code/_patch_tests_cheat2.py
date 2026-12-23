p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\test_reward_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace("""for mm in (1.0, 1.2):
    bp = p0.copy(); bp[:, 1] = mm
    cb = R.components(bp, p0, q0, q0, 30.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)""",
"""for mm in (1.0, 1.2):
    bp = p0.copy(); bp[:, 1] = mm
    cb = R.components(bp, p0, q0, q0, 30.0, [0, 0], np.zeros(48), np.zeros(48),
                      np.zeros(6), np.array([2.0, 0, 0, 0, 0, 0]),
                      root_pos=np.zeros(3), ref_root_pos=np.array([0.0, 0.0, 1.0]))""")
open(p,"w",encoding="utf-8").write(s); print("ok")
