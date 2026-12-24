p="export_player_data.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            frames.append({"t": round(k / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(env.d.qpos[0:3], 4).tolist()},
                           "ref": {"q": np.round(ref_q, 4).tolist(), "root": np.round(np.asarray(rpos[0]), 4).tolist()},''',
'''            frames.append({"t": round(k / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(env.d.qpos[0:3], 4).tolist(),
                                      "p": np.round(np.asarray(ppos), 4).tolist()},
                           "ref": {"q": np.round(ref_q, 4).tolist(), "root": np.round(np.asarray(rpos[0]), 4).tolist(),
                                   "p": np.round(np.asarray(rpos), 4).tolist()},''')
open(p,"w",encoding="utf-8").write(s); print("world positions exported")
