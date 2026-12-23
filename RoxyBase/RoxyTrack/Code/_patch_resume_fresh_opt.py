p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        try:
            opt.load_state_dict(ck["opt"]); print("resume: optimizer restored", flush=True)
        except Exception as _e:
            print("resume opt load failed", _e, flush=True)''',
'''        # оптимизатор НЕ восстанавливаем: моменты Adam от старого lr дают KL-взрыв при resume
        print("resume: optimizer state NOT restored (fresh Adam), lr set to floor/cap", flush=True)''')
open(p,"w",encoding="utf-8").write(s); print("resume: fresh optimizer")
