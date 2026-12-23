p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
old='''    # T-pose prefix trim: пока обе руки источника горизонтальны (|dy|<0.35), это ещё не ходьба
    def _armdown(f):
        a = pos[f, idx[mp["Left Elbow"]]] - pos[f, idx[mp["Left Arm"]]]
        b = pos[f, idx[mp["Right Elbow"]]] - pos[f, idx[mp["Right Arm"]]]
        a = a / max(np.linalg.norm(a), 1e-9); b = b / max(np.linalg.norm(b), 1e-9)
        return a[1] < -0.9 and b[1] < -0.9
    k0 = 0
    while k0 < T and not _armdown(k0): k0 += 1
    if k0 >= T: k0 = 0
    if k0 > 0:
        pos = pos[k0:]; rot = rot[k0:]; T = T - k0
    rest_s = pos[0].copy()'''
new='''    # T-pose prefix trim: пока обе руки горизонтальны (|elev|<20°), это ещё не движение
    def _elev(f):
        a = pos[f, idx[mp["Left Elbow"]]] - pos[f, idx[mp["Left Arm"]]]
        b = pos[f, idx[mp["Right Elbow"]]] - pos[f, idx[mp["Right Arm"]]]
        a = a / max(np.linalg.norm(a), 1e-9); b = b / max(np.linalg.norm(b), 1e-9)
        return np.degrees(np.arcsin(np.clip(-0.5 * (a[1] + b[1]), -1, 1)))
    k0 = 0
    while k0 < T and abs(_elev(k0)) < 20: k0 += 1
    if k0 >= T: k0 = 0
    if k0 > 0:
        pos = pos[k0:]; rot = rot[k0:]; T = T - k0
    rest_s = pos[0].copy()'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("trim->elevation patched")
