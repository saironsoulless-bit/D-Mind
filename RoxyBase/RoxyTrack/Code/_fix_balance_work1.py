p="balance_work.py"; s=open(p,encoding="utf-8").read()
s=s.replace('''               "sigma": float(actor.log_std.exp().mean())}''','''               "sigma": float(actor.log_std.detach().exp().mean())}''')
s=s.replace('''rec["step"], surv_s, len(ep_lens), da["alive"], da["tilt"], da["com"], da["anchor"], da["ret_per_step"],''',
'''rec["step"], surv_s, len(ep_lens), da["alive"], da["tilt"], da["com"], da["anchor"], da["ret"],''')
open(p,"w",encoding="utf-8").write(s); print("fixed")
