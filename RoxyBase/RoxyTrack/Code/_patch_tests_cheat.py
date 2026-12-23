p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\test_reward_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''# --- ключевой тест: «выживание без трекинга» не даёт >0.3 при MPJPE>1м ---
big = p0.copy(); big[:, 1] = 1.0
cbig = R.components(big, p0, q0, q0, 60.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)''',
'''# --- ключевой тест: «читер» (стоит на месте, референс ушёл) ---
cheat_v = np.array([0, 0, 0, 0, 0, 0]); ref_v = np.array([2.0, 0, 0, 0, 0, 0])
big = p0.copy(); big[:, 1] = 1.0
cbig = R.components(big, p0, q0, q0, 60.0, [0, 0], np.zeros(48), np.zeros(48), cheat_v, ref_v,
                    root_pos=np.zeros(3), ref_root_pos=np.array([0.0, 0.0, 1.0]))''')
s=s.replace('''big2 = p0.copy(); big2[:, 1] = 0.6
cbig2 = R.components(big2, p0, q0, q0, 60.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)''',
'''big2 = p0.copy(); big2[:, 1] = 0.6
cbig2 = R.components(big2, p0, q0, q0, 60.0, [0, 0], np.zeros(48), np.zeros(48), cheat_v, ref_v,
                     root_pos=np.zeros(3), ref_root_pos=np.array([0.0, 0.0, 1.0]))''')
s=s.replace('chk("no freelunch: MPJPE=1m total<=0.3", tbig <= 0.3, tbig)','chk("CHEAT: MPJPE=1m total<0.05", tbig < 0.05, tbig)')
s=s.replace('chk("no freelunch 0.6m", R.total(cbig2) <= 0.3, R.total(cbig2))','chk("CHEAT: MPJPE=0.6m total<0.05", R.total(cbig2) < 0.05, R.total(cbig2))')
s=s.replace('chk("TREND: MPJPE=%.1f -> total<0.25" % mm, tb < 0.25, round(tb, 4))','chk("CHEAT: MPJPE=%.1f -> total<0.05" % mm, tb < 0.05, round(tb, 4))')
open(p,"w",encoding="utf-8").write(s); print("cheat tests updated")
