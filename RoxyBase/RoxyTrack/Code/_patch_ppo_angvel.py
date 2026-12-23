p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
old="""            dq = env.Q[t2] - env.Q[t1]
            rv = np.concatenate([(dq[0:3]) * 15.0, np.zeros(3)])
            wq1 = env.Q[t1][3:7]; wq2 = env.Q[t2][3:7]
            if np.dot(wq1, wq2) < 0: wq2 = -wq2
            dq_q = min(1.0, float(np.dot(wq1, wq2)))
            ang = 2 * np.arccos(np.clip(dq_q, -1, 1)) * 15.0
            rv[3:6] = 0.0"""
new="""            dq = env.Q[t2] - env.Q[t1]
            dtt = (t2 - t1) / 30.0
            rv = np.zeros(6)
            rv[0:3] = dq[0:3] / max(dtt, 1e-6)
            wq1 = env.Q[t1][3:7]; wq2 = env.Q[t2][3:7]
            # wxyz: dq_q = wq2 * conj(wq1)
            ax, ay, az, aw = wq1
            cx, cy, cz, cw = -ax, -ay, -az, aw
            bx, by, bz, bw = wq2
            qx = bw * cx + bx * cw + by * cz - bz * cy
            qy = bw * cy - bx * cz + by * cw + bz * cx
            qz = bw * cz + bx * cy - by * cx + bz * cw
            qw = bw * cw - bx * cx - by * cy - bz * cz
            if qw < 0: qx, qy, qz, qw = -qx, -qy, -qz, -qw
            vn = (qx * qx + qy * qy + qz * qz) ** 0.5
            ang = 2 * np.arctan2(vn, qw)
            if vn > 1e-9:
                rv[3:6] = np.array([qx, qy, qz]) / vn * (ang / max(dtt, 1e-6))"""
assert old in s; s=s.replace(old,new); open(p,"w",encoding="utf-8").write(s); print("angvel ref fixed")
