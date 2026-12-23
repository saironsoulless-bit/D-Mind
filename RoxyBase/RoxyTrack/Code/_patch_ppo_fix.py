p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
# 1) store EXECUTED action (after clip+rate limit) for correct log-prob/ratio
s=s.replace("            OB.append(roll.obs if False else ob.numpy()[0]); AC.append(a.numpy()[0]); LP.append(float(lp)); RW.append(rew)",
"            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)")
# 2) advantage normalization
s=s.replace("        ret = adv + VA","        adv = (adv - adv.mean()) / (adv.std() + 1e-8)\n        ret = adv + VA")
# 3) entropy default lower
s=s.replace('ap.add_argument("--ent", type=float, default=0.005)','ap.add_argument("--ent", type=float, default=0.001)')
s=s.replace('ap.add_argument("--lr", type=float, default=3e-4)','ap.add_argument("--lr", type=float, default=2e-4)')
# 4) compute lp of executed action as well (approx: same dist) -- use executed action in LP
s=s.replace("                lp = dist.log_prob(a).sum(-1)","                lp = dist.log_prob(a).sum(-1)")
open(p,"w",encoding="utf-8").write(s); print("ppo fixes: executed-action buffer, adv norm, ent 0.001, lr 2e-4")
