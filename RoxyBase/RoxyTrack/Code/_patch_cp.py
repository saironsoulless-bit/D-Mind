p=r"reward_dm.py"
s=open(p,encoding="utf-8").read()
s=s.replace("W_COM = 0.10","W_COM = 0.10\nW_CP = 0.08      # capture point / баланс (0.05-0.10)")
s=s.replace("SIGMA_COM = 0.15","SIGMA_COM = 0.15\nSIGMA_CP = 0.20")
s=s.replace('''               ee_err=None, com_err=None, joint_vel_err=None, lam_reg=1.0):''',
'''               ee_err=None, com_err=None, joint_vel_err=None, lam_reg=1.0, cp_err=None):''')
s=s.replace('''    r_alive = 1.0 if (alive and e_pos < ALIVE_MPJPE) else 0.0''',
'''    if cp_err is not None:
        r_cp = float(np.exp(-float(np.asarray(cp_err, float) @ np.asarray(cp_err, float)) / (2 * SIGMA_CP ** 2)))
    else:
        r_cp = 0.0
    r_alive = 1.0 if (alive and e_pos < ALIVE_MPJPE) else 0.0''')
s=s.replace('''            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel}''','''            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel, "r_cp": r_cp}''')
s=s.replace('''            + W_ROOT_POS * c.get("r_root_pos", 0.0) + W_ROOT_VEL * c.get("r_root_vel", 0.0))''',
'''            + W_ROOT_POS * c.get("r_root_pos", 0.0) + W_ROOT_VEL * c.get("r_root_vel", 0.0)
            + W_CP * c.get("r_cp", 0.0))''')
open(p,"w",encoding="utf-8").write(s); print("capture-point term added")
