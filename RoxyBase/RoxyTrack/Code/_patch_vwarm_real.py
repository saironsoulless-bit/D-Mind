p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        if do_vwarm:
            _vwarm += 1
            for g in opt.param_groups: g["lr"] = 0.0''',
'''        if do_vwarm:
            # НАСТОЯЩИЙ value warmup: 40 шагов только по критику (актор не трогаем)
            vopt = torch.optim.Adam(critic.parameters(), lr=1e-3)
            for _ in range(40):
                mb = rng.integers(0, len(OB), 256)
                vq = critic(torch.from_numpy(OB[mb]))
                vlq = ((vq - torch.from_numpy(ret[mb])) ** 2).mean()
                if not torch.isfinite(vlq):
                    break
                vopt.zero_grad(); vlq.backward(); vopt.step()
            _vwarm += 1''')
open(p,"w",encoding="utf-8").write(s); print("real value warmup (40 critic-only steps)")
