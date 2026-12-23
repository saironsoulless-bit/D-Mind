p=r"reflex_mj.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''                    for b in self.vest_bodies:
                        bj = m.body(b)
                        for jn_id in range(int(bj.jntnum)):
                            j = int(bj.jntadr) + jn_id
                            if m.jnt_type[j] != 3:   # hinge
                                continue
                            ax_local = np.zeros(3)
                            ax_local[:] = m.jnt_axis[j]
                            R = d.xmat[b].reshape(3, 3)
                            ax_w = R @ ax_local
                            d.qfrc_applied[m.jnt_dofadr[j]] += float(ax_w @ axis) * tau_total''',
'''                    jt = np.ravel(m.jnt_type); ja = m.jnt_axis; jd = np.ravel(m.jnt_dofadr)
                    for b in self.vest_bodies:
                        bj = m.body(b)
                        jn0 = int(np.ravel(bj.jntadr)[0]); jn1 = int(np.ravel(bj.jntnum)[0])
                        R = d.xmat[b].reshape(3, 3)
                        for j in range(jn0, jn0 + jn1):
                            if int(jt[j]) != 3:   # hinge
                                continue
                            ax_w = R @ ja[j]
                            d.qfrc_applied[int(jd[j])] += float(ax_w @ axis) * tau_total''')
open(p,"w",encoding="utf-8").write(s); print("vest loop fixed")
