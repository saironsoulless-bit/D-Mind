import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code"
files=["walk1_v3","CMU_02_01_walk_v3","CMU_02_03_run_v3","LAFAN1_run1_subject2_v3","Bandai_walk_normal_001_v3","SOMA_jump_and_land_heavy_001_v3","100STYLE_Neutral_FW_v3"]
def qnorm(v): return v/np.linalg.norm(v)
for fn in files:
    d=np.load(V+"\\"+fn+".npz",allow_pickle=True); wq=d["world_quat"].astype(float); n=[str(x) for x in d["names"]]; T=len(wq)
    out=[]
    for b in ("Left Foot","Right Foot"):
        dq=B3.qmul(wq[:,n.index(b)], np.broadcast_to(B3.qconj(B3.WQ_T[b]),(T,4)))
        nrm=B3.qrot(dq, np.broadcast_to(np.array([0.,-1.,0.]),(T,3)))
        out.append("up%% %.2f meanY %.2f"%( (nrm[:,1]>0).mean(), nrm[:,1].mean()))
    # toe symmetry
    for tb in ("Left Toe","Right Toe"):
        pass
    aL=None;aR=None
    ts=[]
    for tb in ("Left Toe","Right Toe"):
        dd=B3.qmul(wq[:,n.index(tb)], np.broadcast_to(B3.qconj(B3.WQ_T[tb]),(T,4)))
        ts.append(float(np.degrees(2*np.arccos(np.clip(np.abs(dd[:,3]),-1,1))).mean()))
    print("%-28s Lfoot[%s] Rfoot[%s] toe mean L %.1f R %.1f"%(fn,out[0],out[1],ts[0],ts[1]))
    # shoulder-vs-hip angle for 100style only
    if "100STYLE" in fn or "walk1" in fn:
        wp=d["world_pos"].astype(float)
        ang=[]
        for f in range(0,T,max(1,T//10)):
            sh=wp[f,5]-wp[f,9]; hip=wp[f,13]-wp[f,17]
            ang.append(np.degrees(np.arccos(np.clip(np.dot(sh,hip)/np.linalg.norm(sh)/np.linalg.norm(hip),-1,1))))
        print("    shoulder-vs-hip mean %.1f max %.1f"%(np.mean(ang),np.max(ang)))
