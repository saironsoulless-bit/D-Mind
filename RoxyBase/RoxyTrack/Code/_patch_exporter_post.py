p="export_player_data.py"
s=open(p,encoding="utf-8").read()
start=s.index("        env.reset(frame=int(args.start))")
end=s.index('        episodes.append({"ckpt": os.path.basename(cp), "clip": args.clip,')
new='''        env.reset(frame=int(args.start))
        frames = []
        surv = 0
        for k in range(args.frames):
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            surv += 1
            t = min(env.frame, env.T - 1)
            ppos, pquat, _, _ = env.model_state()
            rpos, rquat, _, _ = env.ref_state(t)
            mp = float(np.linalg.norm(ppos - rpos, axis=1).mean())
            pol_q = np.zeros((len(names), 4), dtype=np.float32); pol_q[:, 0] = 1
            ref_q = np.zeros((len(names), 4), dtype=np.float32); ref_q[:, 0] = 1
            for i, n in enumerate(names):
                if n in NAMES:
                    j = NAMES.index(n)
                    pol_q[i] = pquat[j]; ref_q[i] = rquat[j]
                elif n in skel:
                    pol_q[i] = skel[n]["worldQuat"]; ref_q[i] = skel[n]["worldQuat"]
            frames.append({"t": round((k + 1) / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(env.d.qpos[0:3], 4).tolist(),
                                      "p": np.round(np.asarray(ppos), 4).tolist()},
                           "ref": {"q": np.round(ref_q, 4).tolist(), "root": np.round(np.asarray(rpos[0]), 4).tolist(),
                                   "p": np.round(np.asarray(rpos), 4).tolist()},
                           "m": {"mpjpe": round(mp, 3), "ncon": env.policy_ncon(), "ncon_ref": env.ref_ncon(t),
                                 "h": round(float(env.d.qpos[1]), 3)}})
            # ТОТ ЖЕ ET, что в eval_ramp: состояние ПОСЛЕ шага, ref на новом кадре
            if float(env.d.qpos[1]) < 0.6 or torso_up_y(pquat) < 0.8 or mp > 0.8:
                break
'''
s=s[:start]+new+s[end:]
open(p,"w",encoding="utf-8").write(s); print("exporter loop restructured: record after step")
