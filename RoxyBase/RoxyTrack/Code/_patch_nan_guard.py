p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()
# guard: NaN-safe KL logging + no early break (откат)
s=s.replace('''                    approx_kl = ((ratio - 1) - logratio).mean().item()
                    clip_frac = ((ratio - 1).abs() > args.clip).float().mean().item()''',
'''                    approx_kl = float(((ratio - 1) - logratio).mean().item())
                    clip_frac = float(((ratio - 1).abs() > args.clip).float().mean().item())
                    if not np.isfinite(approx_kl): approx_kl = 0.0
                    if not np.isfinite(clip_frac): clip_frac = 0.0''')
s=s.replace('''            # early-stop эпохи по KL (стандарт PPO): держим KL около desired
            if float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                break''','''            # early-stop отключён (давал NaN в ratio)''')
# NaN guard on loss
s=s.replace('''                opt.zero_grad(); loss.backward(); torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0); opt.step()''',
'''                if not torch.isfinite(loss):
                    opt.zero_grad(); continue
                opt.zero_grad(); loss.backward()
                torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                opt.step()''')
open(p,"w",encoding="utf-8").write(s); print("NaN guards, early-stop off")
