import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from eval_balance_work import load_ckpt
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
ra,b=load_ckpt(os.path.join(BC,'balance_work.pt'))
base_sd={k:(v.clone() if torch.is_tensor(v) else v) for k,v in ra.pol.state_dict().items() if not k.startswith('log_std')}
sd={k:v.clone() for k,v in base_sd.items()}
sd['net.4.bias']=sd['net.4.bias']+torch.as_tensor(b,dtype=torch.float32)
torch.save({'state_dict':sd,'obs_dim':219,'act_dim':48,'hidden':256,'global_step':198656,'note':'balance_work baked'}, os.path.join(BC,'balance_work_baked.pt'))
sdz={k:torch.zeros_like(v) if v.is_floating_point() and k.startswith('net.') else v.clone() for k,v in base_sd.items()}
sdz['net.4.bias']=torch.as_tensor(b,dtype=torch.float32)
torch.save({'state_dict':sdz,'obs_dim':219,'act_dim':48,'hidden':256,'global_step':0,'note':'zero-policy = q_rest_work'}, os.path.join(BC,'zero_work_baked.pt'))
print('keys',list(sd.keys())[:4],'...')
from bc_train_fast import Policy
p=Policy(219,48,256); p.load_state_dict(sd); p.eval()
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
ob=torch.as_tensor(env.obs()[None],dtype=torch.float32)
with torch.no_grad(): print('baked vs residual max diff',(p(ob)-ra(ob)).abs().max().item())
