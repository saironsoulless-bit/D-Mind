p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
s=s.replace('''                           com_err=com_rel, joint_vel_err=jv_err, lam_reg=self.lam_reg,
                           cp_err=(_xi - _xi_ref)[[0, 2]])''',
'''                           com_err=com_rel, joint_vel_err=jv_err, lam_reg=self.lam_reg,
                           cp_err=(_xi - _xi_ref)[[0, 2]],
                           ncon_err=float(env.policy_ncon() - env.ref_ncon(t)))''')
# early-stop: проверять после КАЖДОГО минибатча, а не только в конце эпохи
s=s.replace('''                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(_e); vls.append(_v)
                _kl_ep.append(approx_kl)''','''                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(_e); vls.append(_v)
                _kl_ep.append(approx_kl)
                if float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                    es_hits += 1; break''')
s=s.replace('''            if len(_kl_ep) and float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                es_hits += 1
                break   # rsl_rl-style early stop: не считаем следующие эпохи''','''            if len(_kl_ep) and float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                break   # rsl_rl-style early stop: не считаем следующие эпохи''')
open(p,"w",encoding="utf-8").write(s); print("early-stop per minibatch + contact term wired")
