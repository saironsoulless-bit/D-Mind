import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def lowpts():
    # lowest point per capsule and its (x,z) if near floor
    out=[]
    for g in sole:
        c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); r=m.geom_size[g,0]; hl=m.geom_size[g,1]
        # lowest point: c - axis*hl*sign(axis_y) - (0,r,0)
        ay=R[1,2]; p=c - R[:,2]*hl*np.sign(ay) - np.array([0,r,0])
        out.append((p[0],p[2],p[1]))
    return np.array(out)
def hull(pts):
    pts=sorted(map(tuple,pts)); 
    def cross(o,a,b): return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    lo=[]
    for p in pts:
        while len(lo)>=2 and cross(lo[-2],lo[-1],p)<=0: lo.pop()
        lo.append(p)
    up=[]
    for p in reversed(pts):
        while len(up)>=2 and cross(up[-2],up[-1],p)<=0: up.pop()
        up.append(p)
    return np.array(lo[:-1]+up[:-1])
def inside(poly,p):
    return all((poly[(i+1)%len(poly)][0]-poly[i][0])*(p[1]-poly[i][1])-(poly[(i+1)%len(poly)][1]-poly[i][1])*(p[0]-poly[i][0])>=-1e-9 for i in range(len(poly)))
env.set_clip("walk1_v3.npz")
cnt=0; good=[]
for f in range(0,len(env.Q),10):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d)
    lp=lowpts(); ms=lp[:,2].min(); d.qpos[1]-=ms; env.mj.mj_forward(m,d); lp=lowpts()
    near=lp[lp[:,2]<0.008]
    if len(near)>=4:
        poly=hull(near[:,:2]); com=d.subtree_com[1]
        if inside(poly,com[[0,2]]): good.append(f)
    cnt+=1
print("frames checked",cnt,"balanced flat frames:",good[:20],"count",len(good))
