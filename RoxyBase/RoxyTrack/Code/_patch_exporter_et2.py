p="export_player_data.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            env.step(np.clip(a, env.lo, env.hi))
            surv += 1
            _t = min(env.frame, env.T - 1)
            _mp = float(np.linalg.norm(ppos - rpos, axis=1).mean())
            # ТОТ ЖЕ ET, что в eval_ramp: высота<0.6 ИЛИ tilt<0.8 ИЛИ MPJPE>0.8
            if float(env.d.qpos[1]) < 0.6 or torso_up_y(pquat) < 0.8 or _mp > 0.8:
                break''','''            env.step(np.clip(a, env.lo, env.hi))
            surv += 1
            _ppost, _qpost, _, _ = env.model_state()
            _mp = float(np.linalg.norm(_ppost - rpos, axis=1).mean())
            # ТОТ ЖЕ ET, что в eval_ramp: высота<0.6 ИЛИ tilt<0.8 ИЛИ MPJPE>0.8 (состояние ПОСЛЕ шага)
            if float(env.d.qpos[1]) < 0.6 or torso_up_y(_qpost) < 0.8 or _mp > 0.8:
                break''')
open(p,"w",encoding="utf-8").write(s); print("post-step state for ET")
