p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()

# guard: mu finite check in update
s=s.replace('''                mu = actor(ob); sd = actor.log_std.exp()
                dist = torch.distributions.Normal(mu, sd)''','''                mu = actor(ob); sd = actor.log_std.exp()
                if not torch.isfinite(mu).all():
                    opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, sd)''')

# snapshot/rollback around each update
s=s.replace('''                if not torch.isfinite(loss):
                    opt.zero_grad(); continue
                opt.zero_grad(); loss.backward()
                torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                opt.step()''',
'''                if not torch.isfinite(loss):
                    opt.zero_grad(); continue
                _snap = [prm.detach().clone() for prm in list(actor.parameters()) + list(critic.parameters())]
                opt.zero_grad(); loss.backward()
                _gn = torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                if not torch.isfinite(_gn):
                    with torch.no_grad():
                        for prm, old in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(old)
                    opt.zero_grad(); continue
                opt.step()
                if not all(torch.isfinite(prm).all() for prm in list(actor.parameters()) + list(critic.parameters())):
                    with torch.no_grad():
                        for prm, old in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(old)
                    opt.zero_grad(); continue''')

# entropy/value logging guards
s=s.replace('''                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(ent.item()); vls.append(v_loss.item())''',
'''                _e = float(ent.item()); _v = float(v_loss.item())
                if not np.isfinite(_e): _e = 0.0
                if not np.isfinite(_v): _v = 0.0
                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(_e); vls.append(_v)''')
open(p,"w",encoding="utf-8").write(s); print("full NaN guards + rollback")
