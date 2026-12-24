s=open('ppo_idle.py',encoding='utf-8').read()
old="""        def _mean_mode(keys, mode):
            v = [e[k] / max(e["steps"], 1) for e in ep_log if e["mode"] == mode]
            return float(np.mean(v)) if v else None"""
new="""        def _mean_mode(keys, mode):
            k = keys[0]
            v = [e[k] / max(e["steps"], 1) for e in ep_log if e["mode"] == mode]
            return float(np.mean(v)) if v else None"""
assert old in s
s=s.replace(old,new,1)
open('ppo_idle.py','w',encoding='utf-8').write(s)
print('mean_mode fixed')
