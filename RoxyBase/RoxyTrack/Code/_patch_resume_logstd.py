p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        actor.load_state_dict(sd)
        start_iter = int(ck.get("iter", 0))''','''        actor.load_state_dict(sd)
        try:
            if "log_std" in ck:
                actor.log_std.data.copy_(torch.tensor(ck["log_std"], dtype=torch.float32))
        except Exception:
            pass
        start_iter = int(ck.get("iter", 0))''')
open(p,"w",encoding="utf-8").write(s); print("log_std resume")
