import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
for name,ds,path in [("100style","100STYLE",V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh"),("lafan_walk1","LAFAN1",V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh")]:
    m=B.parse_bvh(path); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}; T=m["n_frames"]
    posm=pos.copy(); posm[:,:,0]*=-1
    r0=rot[0].copy(); r0[:,1]*=-1; r0[:,2]*=-1
    mp=B.MAP[ds]
    # probe frames
    fr=[0,T//4,T//2,3*T//4]
    errs=[]
    for f in fr:
        for b,ch in (("Left Arm","Left Elbow"),("Left leg","Left Knee"),("Spine","Chest"),("Hips","Hips")):
            pass
    # compute direction error for limbs under world-copy
    for f in fr:
        for b,ch in (("Left Arm","Left Elbow"),("Right Arm","Right Elbow"),("Left leg","Left Knee"),("Right leg","Right Knee"),("Left Shoulder","Left Arm")):
            sb=idx[mp[b]]; sc=idx[mp[ch]]
            d_src=posm[f,sc]-posm[f,sb]; d_src=d_src/np.linalg.norm(d_src)
            # target direction: q_src_world applied to target local rest dir
            q=rot[f,sb].copy(); q[1]*=-1; q[2]*=-1
            local=B.qrot(B.qconj(B3.WQ_T[b]), B3.WP_T[ch]-B3.WP_T[b])
            d_tgt=B.qrot(q, local); d_tgt/=np.linalg.norm(d_tgt)
            errs.append(np.degrees(np.arccos(np.clip(np.dot(d_src,d_tgt),-1,1))))
    print("%s world-copy direction err mean %.1f max %.1f"%(name,np.mean(errs),np.max(errs)))
