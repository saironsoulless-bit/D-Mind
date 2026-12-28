import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import subprocess
BC = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
cks = ['ppo_vel_shape_3a_ck401k.pt','ppo_vel_shape_3a_ck501k.pt','ppo_vel_shape_3a_ck700k.pt','ppo_vel_shape_3b_ck100k.pt','ppo_vel_shape_3b_ck200k.pt','ppo_vel_shape_3b_ck301k.pt','ppo_vel_shape_3b.pt']
out=[]
for c in cks:
    r=subprocess.run([sys.executable,'eval_phase_long.py',os.path.join(BC,c)],capture_output=True,text=True,encoding='utf-8',errors='replace')
    line=r.stdout.strip().splitlines()[-1] if r.stdout.strip() else r.stderr[-200:]
    print(line); out.append(line)
open(os.path.join(BC,'eval_phase_long.txt'),'w',encoding='utf-8').write('\n'.join(out))
