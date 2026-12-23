p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
s=s.replace('''                if not torch.isfinite(mu).all():
                    opt.zero_grad(); continue''','''                if not torch.isfinite(mu).all():
                    print("GUARD mu nan at it", it, "step", gstep, flush=True)
                    opt.zero_grad(); continue''')
s=s.replace('''                if not torch.isfinite(loss):
                    opt.zero_grad(); continue''','''                if not torch.isfinite(loss):
                    print("GUARD loss nan at it", it, "step", gstep, flush=True)
                    opt.zero_grad(); continue''')
s=s.replace('''                if not torch.isfinite(_gn):
                    with torch.no_grad():''','''                if not torch.isfinite(_gn):
                    print("GUARD grad nan at it", it, "step", gstep, flush=True)
                    with torch.no_grad():''')
open(p,"w",encoding="utf-8").write(s); print("guards print")
