p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()
old='''        for ep in range(args.epochs):
            rng.shuffle(idx)
            for s in range(0, args.rollout, args.minibatch):'''
new='''        for ep in range(args.epochs):
            rng.shuffle(idx)
            _kl_ep = []
            for s in range(0, args.rollout, args.minibatch):'''
assert old in s; s=s.replace(old,new)
s=s.replace('''                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(ent.item()); vls.append(v_loss.item())''',
'''                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(ent.item()); vls.append(v_loss.item())
                _kl_ep.append(approx_kl)''')
s=s.replace('''                opt.zero_grad(); loss.backward(); torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0); opt.step()''',
'''                opt.zero_grad(); loss.backward(); torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0); opt.step()
            # early-stop эпохи по KL (стандарт PPO): держим KL около desired
            if float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                break''')
open(p,"w",encoding="utf-8").write(s); print("early-stop по KL добавлен")
