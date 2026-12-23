import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B3
V=r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"
m=B3.parse_bvh(V); pos,rot,lrot=B3.fk(m); idx={x:i for i,x in enumerate(m["joints"])}; T=m["n_frames"]
print([j for j in m["joints"] if "oe" in j or "oot" in j or "Leg" in j])
for s in ("Toes_L","Toes_R"):
    q=lrot[:,idx[s]]
    print(s,"channel names",m["channels"][idx[s]])
    for f in (0,10,20,40,80,120,160,190):
        print("  f%d local %s"%(f,np.round(q[f],2)))
print("Left local rest",lrot[0,idx["Toes_L"]],"Right local rest",lrot[0,idx["Toes_R"]])
# check if right toe angle matches left shifted
aL=[];aR=[]
for f in range(T):
    dd=B3.qmul(lrot[f,idx["Toes_L"]],B3.qconj(lrot[0,idx["Toes_L"]])); aL.append(2*np.degrees(np.arccos(np.clip(abs(dd[3]),-1,1))))
    dd=B3.qmul(lrot[f,idx["Toes_R"]],B3.qconj(lrot[0,idx["Toes_R"]])); aR.append(2*np.degrees(np.arccos(np.clip(abs(dd[3]),-1,1))))
print("L[::10]",np.round(aL[::10],0)); print("R[::10]",np.round(aR[::10],0))
