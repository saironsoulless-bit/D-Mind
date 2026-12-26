import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from g1_env import G1Env
from g1_ppo import MLP
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
ck=torch.load(os.path.join(BC,'g1_ppo.pt'),weights_only=False)
env=G1Env(alpha=ck['alpha']); actor=MLP(ck['obs_dim'],ck['act_dim'],ck.get('hidden',256)); actor.load_state_dict(ck['state_dict']); actor.eval()
ob=env.reset(); hL=[];hR=[];vx=[];contacts=[]
for k in range(60):
    with torch.no_grad(): a=actor(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
    ob=env.step(a); i=env.info()
    hL.append(float(env.d.xpos[env.lfoot_body][2])); hR.append(float(env.d.xpos[env.rfoot_body][2]))
    vx.append(i['vfwd']); lc,rc=env.foot_contacts(); contacts.append((int(lc),int(rc)))
hL=np.array(hL);hR=np.array(hR)
print('foot z: L %.3f..%.3f R %.3f..%.3f'%(hL.min(),hL.max(),hR.min(),hR.max()))
print('foot lift (max-min): L %.3f m R %.3f m'%(hL.max()-hL.min(),hR.max()-hR.min()))
print('contacts L-only %d, R-only %d, both %d, none %d'%(sum(1 for c in contacts if c==(1,0)),sum(1 for c in contacts if c==(0,1)),sum(1 for c in contacts if c==(1,1)),sum(1 for c in contacts if c==(0,0))))
print('vfwd first 30 frames (30 Hz):', np.round(vx[:30],2))
print('x displacement at k=42: %.3f'%(env.d.qpos[0]))
# start foot z
ob=env.reset(); print('start foot z: L %.3f R %.3f'%(env.d.xpos[env.lfoot_body][2],env.d.xpos[env.rfoot_body][2]))
