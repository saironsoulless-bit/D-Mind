p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
# LP must correspond to the EXECUTED action (after clip + rate limit)
s=s.replace('''            a_np = np.clip(np.clip(a_raw, prev - 0.25, prev + 0.25), env.lo, env.hi)''',
'''            a_np = np.clip(np.clip(a_raw, prev - 0.25, prev + 0.25), env.lo, env.hi)
            with torch.no_grad():
                _dist = torch.distributions.Normal(mu, actor.log_std.exp())
                lp = _dist.log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)''')
open(p,"w",encoding="utf-8").write(s); print("LP on executed action")
