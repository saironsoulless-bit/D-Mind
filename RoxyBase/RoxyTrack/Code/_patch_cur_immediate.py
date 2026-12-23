p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
s=s.replace('''            _rel = gstep - start_iter * args.rollout
            if 200000 <= _rel < 400000:''','''            _rel = gstep - start_iter * args.rollout
            if _rel < 400000:''')
open(p,"w",encoding="utf-8").write(s); print("curriculum active immediately (first 400k of run)")
