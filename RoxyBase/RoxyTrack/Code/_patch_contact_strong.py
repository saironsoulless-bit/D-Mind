p=r"reward_dm.py"
s=open(p,encoding="utf-8").read()
s=s.replace("W_CONTACT = 0.12  # соответствие числа контактов эталону (анти-«полёт»)\nSIGMA_NCON = 1.0",
"W_CONTACT = 0.25  # соответствие числа контактов эталону (анти-«полёт»)\nSIGMA_NCON = 0.5\nW_FLIGHT = 0.20   # штраф за полёт: недостающие контакты относительно эталона")
s=s.replace("               ee_err=None, com_err=None, joint_vel_err=None, lam_reg=1.0, cp_err=None, ncon_err=None):",
"               ee_err=None, com_err=None, joint_vel_err=None, lam_reg=1.0, cp_err=None, ncon_err=None,\n               ncon_pol=None, ncon_ref=None):")
s=s.replace('''    if ncon_err is not None:
        r_contact = float(np.exp(-float(ncon_err) ** 2 / (2 * SIGMA_NCON ** 2)))
    else:
        r_contact = 0.0''','''    if ncon_err is not None:
        r_contact = float(np.exp(-float(ncon_err) ** 2 / (2 * SIGMA_NCON ** 2)))
    else:
        r_contact = 0.0
    if ncon_pol is not None and ncon_ref is not None and ncon_ref > 0:
        flight_pen = max(0.0, float(ncon_ref) - float(ncon_pol)) / max(float(ncon_ref), 1.0)
    else:
        flight_pen = 0.0''')
s=s.replace('''            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel, "r_cp": r_cp, "r_contact": r_contact}''',
'''            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel, "r_cp": r_cp, "r_contact": r_contact,
            "flight_pen": flight_pen}''')
s=s.replace('''            + W_CP * c.get("r_cp", 0.0) + W_CONTACT * c.get("r_contact", 0.0))''',
'''            + W_CP * c.get("r_cp", 0.0) + W_CONTACT * c.get("r_contact", 0.0)
            - W_FLIGHT * c.get("flight_pen", 0.0))''')
open(p,"w",encoding="utf-8").write(s)

q=r"ppo_track2.py"
t=open(q,encoding="utf-8-sig").read()
t=t.replace('''                           cp_err=(_xi - _xi_ref)[[0, 2]],
                           ncon_err=float(env.policy_ncon() - env.ref_ncon(t)))''',
'''                           cp_err=(_xi - _xi_ref)[[0, 2]],
                           ncon_err=float(env.policy_ncon() - env.ref_ncon(t)),
                           ncon_pol=env.policy_ncon(), ncon_ref=env.ref_ncon(t))''')
open(q,"w",encoding="utf-8").write(t); print("contact 0.25, sigma 0.5, flight penalty 0.20")
