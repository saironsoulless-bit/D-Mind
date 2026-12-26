p='ppo_vel_norm.py'; s=open(p,encoding='utf-8').read()
old="""            a_np = a.numpy()[0]
            a_clip = np.clip(a_np, a_lo, a_hi) if False else np.clip(a_np, None, None)
            a_c = np.clip(a_np, np.maximum(a_lo, -1e5), np.minimum(a_hi, 1e5))   # ограничение ctrlrange суставами
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_c[None], dtype=torch.float32)).sum(-1)
            ctrl = to_ctrl(a_c)
            nobs, rew, term, trunc, info = roll.step(ctrl)
            OB.append(ob.numpy()[0]); AC.append(a_c.copy()); LP.append(float(lp)); RW.append(rew)"""
new="""            a_np = a.numpy()[0]                       # сырой сэмпл (log_prob по нему — без клиппинга!)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            ctrl = to_ctrl(a_np)                      # ctrl клиппится к лимитам суставов внутри to_ctrl
            nobs, rew, term, trunc, info = roll.step(ctrl)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("a_sat=float((np.abs(AC) > ETA_H).mean())","a_sat=float((np.abs(AC) > ETA_H).mean())")
open(p,'w',encoding='utf-8').write(s); print('patched logprob')
