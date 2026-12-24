import sys, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
m=None
def hull(P):
    P=sorted(set(map(tuple,P)))
    if len(P)<3: return P
    def cross(o,a,b): return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    lo=[]
    for p in P:
        while len(lo)>=2 and cross(lo[-2],lo[-1],p)<=0: lo.pop()
        lo.append(p)
    up=[]
    for p in reversed(P):
        while len(up)>=2 and cross(up[-2],up[-1],p)<=0: up.pop()
        up.append(p)
    return lo[:-1]+up[:-1]
def point_in_hull_margin(pt,H):
    # convex CCW: signed distance to nearest edge (positive inside)
    best=1e9; inside=True
    for i in range(len(H)):
        a=H[i]; b=H[(i+1)%len(H)]
        ex,ez=b[0]-a[0],b[1]-a[1]; L=np.hypot(ex,ez)
        if L<1e-9: continue
        # inward normal for CCW in (x,z): (-ez, ex)
        nx,nz=-ez/L, ex/L
        d=(pt[0]-a[0])*nx+(pt[1]-a[1])*nz
        if d<0: inside=False
        best=min(best,d)
    return best if inside else -abs(best)
def support(env):
    ys=env._sole_heights(env.d); pts=[]
    for i,g in enumerate(env._sole):
        if ys[i]<0.01:
            c=env.d.geom_xpos[g]; R=env.d.geom_xmat[g].reshape(3,3)
            ax=R[:,2]*m.geom_size[g,1]   # capsule axis = local z
            for s in (-1,1):
                pts.append((c[0]+s*ax[0], c[2]+s*ax[2]))
    if len(pts)<2: return None, None
    H=hull(pts); com=env.d.subtree_com[1]
    return H, point_in_hull_margin((com[0],com[2]),H)
def ankle_moments(env):
    # ankle joints: Left_Foot_X/Y/Z, Right_Foot_X/Y/Z -> actuator forces from d.actuator_force
    names=[j['name'] for j in env.r.joints]
    idx=[i for i,n in enumerate(names) if n in ('Left_Foot_X','Left_Foot_Y','Left_Foot_Z','Right_Foot_X','Right_Foot_Y','Right_Foot_Z')]
    return idx
def run(pol, n_ep=8, seed=0, ctrl_const=None):
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    global m; m=env.m
    env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'); env.reset(frame=0)
    idx=ankle_moments(env); print("ankle joints idx",idx,"names",[env.r.joints[i]['name'] for i in idx])
    rows=[]
    for e in range(n_ep):
        env.reset(frame=0); traj=[]
        for k in range(150):
            if ctrl_const is not None: a=ctrl_const.copy()
            else:
                with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi))
            H,mg=support(env)
            traj.append(dict(k=k,h=float(env.d.qpos[1]),mg=(None if mg is None else round(float(mg),4)),
                             af=env.d.actuator_force[idx].copy(), com=env.d.subtree_com[1][[0,2]].copy(), qvel=env.d.qvel[0:6].copy()))
            if env.d.qpos[1]<0.6: break
        rows.append(traj)
    return rows
qw=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
for nm,pol,cc in (('ZERO(const q_work)',None,qw),('BC+DAgger',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')[0],None),
                  ('ppo_work@200k',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck200k.pt')[0],None)):
    rows=run(pol,n_ep=6,ctrl_const=cc)
    print("===",nm)
    for e,tr in enumerate(rows):
        mgs=[t['mg'] for t in tr if t['mg'] is not None]
        T=len(tr)
        # last 10 steps before fall
        last=tr[max(0,T-10):]
        print("  ep%d T=%.2fs n=%d | margin start %.3f mid %.3f end %.3f | min %.3f | h_end %.3f"%(
            e,T/30.0,T,mgs[0] if mgs else float('nan'),mgs[len(mgs)//2] if mgs else float('nan'),mgs[-1] if mgs else float('nan'),min(mgs) if mgs else float('nan'),tr[-1]['h']))
