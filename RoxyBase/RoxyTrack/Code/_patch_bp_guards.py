p="balance_pretrain.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''                mu = actor(ob); dist = torch.distributions.Normal(mu, actor.log_std.exp())''',
'''                mu = actor(ob)
                if not torch.isfinite(mu).all():
                    opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, actor.log_std.exp())''')
s=s.replace('''                opt.zero_grad(); loss.backward(); torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0); opt.step()
                _kls.append(kl)''',
'''                if not torch.isfinite(loss):
                    opt.zero_grad(); continue
                _snap = [prm.detach().clone() for prm in list(actor.parameters()) + list(critic.parameters())]
                opt.zero_grad(); loss.backward()
                _gn = torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                if not torch.isfinite(_gn):
                    with torch.no_grad():
                        for prm, oldp in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(oldp)
                    opt.zero_grad(); continue
                opt.step()
                if not all(torch.isfinite(prm).all() for prm in list(actor.parameters()) + list(critic.parameters())):
                    with torch.no_grad():
                        for prm, oldp in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(oldp)
                    opt.zero_grad(); continue
                _kls.append(kl)''')
# ck every 50k
s=s.replace('''        if it % 50 == 49:
            ev = eval_standing(env, actor, rows, 25)''','''        if it % 25 == 24:
            torch.save({"state_dict": actor.state_dict(), "obs_dim": obs_dim, "act_dim": act_dim, "hidden": 256,
                        "note": "balance-pretrain ck", "iter": it + 1,
                        "global_step": (it + 1) * args.rollout}, args.out.replace(".pt", "_ck.pt"))
        if it % 50 == 49:
            ev = eval_standing(env, actor, rows, 25)''')
open(p,"w",encoding="utf-8").write(s); print("guards + ck added")
