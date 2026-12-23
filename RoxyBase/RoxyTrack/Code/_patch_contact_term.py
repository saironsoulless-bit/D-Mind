p=r"reward_dm.py"
s=open(p,encoding="utf-8").read()
s=s.replace("W_CP = 0.08      # capture point / баланс (0.05-0.10)","W_CP = 0.08      # capture point / баланс (0.05-0.10)\nW_CONTACT = 0.12  # соответствие числа контактов эталону (анти-«полёт»)\nSIGMA_NCON = 1.0")
s=s.replace('''               ee_err=None, com_err=None, joint_vel_err=None, lam_reg=1.0, cp_err=None):''',
'''               ee_err=None, com_err=None, joint_vel_err=None, lam_reg=1.0, cp_err=None, ncon_err=None):''')
s=s.replace('''    r_alive = 1.0 if (alive and e_pos < ALIVE_MPJPE) else 0.0''',
'''    if ncon_err is not None:
        r_contact = float(np.exp(-float(ncon_err) ** 2 / (2 * SIGMA_NCON ** 2)))
    else:
        r_contact = 0.0
    r_alive = 1.0 if (alive and e_pos < ALIVE_MPJPE) else 0.0''')
s=s.replace('''            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel, "r_cp": r_cp}''','''            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel, "r_cp": r_cp, "r_contact": r_contact}''')
s=s.replace('''            + W_CP * c.get("r_cp", 0.0))''','''            + W_CP * c.get("r_cp", 0.0) + W_CONTACT * c.get("r_contact", 0.0))''')
open(p,"w",encoding="utf-8").write(s); print("contact term added (W_CONTACT .12)")
