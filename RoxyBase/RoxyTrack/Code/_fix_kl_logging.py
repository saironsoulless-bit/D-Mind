import io
p=r"ppo_track2.py"
s=io.open(p,encoding="utf-8-sig").read()
old = """                    opt.zero_grad(); continue
            if len(_kl_ep) and float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                es_hits += 1
                break   # rsl_rl-style early stop: не считаем следующие эпохи
                _e = float(ent.item()); _v = float(v_loss.item())
                if not np.isfinite(_e): _e = 0.0
                if not np.isfinite(_v): _v = 0.0
                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(_e); vls.append(_v)
                _kl_ep.append(approx_kl)"""
new = """                    opt.zero_grad(); continue
                _e = float(ent.item()); _v = float(v_loss.item())
                if not np.isfinite(_e): _e = 0.0
                if not np.isfinite(_v): _v = 0.0
                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(_e); vls.append(_v)
                _kl_ep.append(approx_kl)
            if len(_kl_ep) and float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                es_hits += 1
                break   # rsl_rl-style early stop: не считаем следующие эпохи"""
print("found:", old in s)
s = s.replace(old, new)
io.open(p,"w",encoding="utf-8").write(s)
print("rewritten")
