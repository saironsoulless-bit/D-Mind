p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\reward_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace("SIGMA_ROT = 0.30","SIGMA_ROT = 0.30\nSIGMA_GATE = 0.25     # rotation-терм гейчится по MPJPE: exp(-e_pos^2/(2*SIGMA_GATE^2))")
s=s.replace('    r_rot = float(np.exp(-(e_rot ** 2) / (2 * SIGMA_ROT ** 2)))',
'    r_rot_raw = float(np.exp(-(e_rot ** 2) / (2 * SIGMA_ROT ** 2)))\n    gate = float(np.exp(-(e_pos ** 2) / (2 * SIGMA_GATE ** 2)))\n    r_rot = r_rot_raw * gate')
s=s.replace('    return {"e_pos": e_pos, "e_rot": e_rot, "r_pos": r_pos, "r_rot": r_rot, "r_vel": r_vel,',
'    return {"e_pos": e_pos, "e_rot": e_rot, "r_pos": r_pos, "r_rot": r_rot, "r_rot_raw": r_rot_raw, "gate": gate, "r_vel": r_vel,')
open(p,"w",encoding="utf-8").write(s); print("gate added")
