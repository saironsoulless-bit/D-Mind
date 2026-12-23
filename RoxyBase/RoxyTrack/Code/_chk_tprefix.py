import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=200)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
el=[]
for f in range(200):
    a=pos[f,idx["LeftForeArm"]]-pos[f,idx["LeftArm"]]; a/=np.linalg.norm(a); el.append(np.degrees(np.arcsin(np.clip(-a[1],-1,1))))
el=np.array(el)
first=np.argmax(el<20) if (el<20).any() else -1
print("first frame with LeftArm down (<20deg):",first)
print("elev profile:", np.round(el[70:105],0))
