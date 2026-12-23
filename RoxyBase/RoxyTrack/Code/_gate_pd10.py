import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
D=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz'
clips=[("LAFAN1",r"\LAFAN1\000065.npz"),("LAFAN1-run",r"\LAFAN1\000059.npz"),("CMU 02_01",r"\CMU_MoCap\000014.npz"),("CMU 02_03",r"\CMU_MoCap\000016.npz"),("Bandai walk",r"\BandaiNamco\000164.npz"),("Bandai?",r"\BandaiNamco\000165.npz"),("SOMA A001",r"\SomaUniform\000000.npz"),("SOMA A001M",r"\SomaUniform\000001.npz"),("100STYLE FW",r"\100STYLE\000415.npz"),("100STYLE ID",r"\100STYLE\000004.npz")]
env=RoxyTrackEnv()
for name,rel in clips:
    env.set_clip(D+rel); env.reset(frame=0); a=env.A[0].copy(); hs=[]; md=0
    for k in range(90):
        env.step(a); hs.append(float(env.d.qpos[1])); md=max(md,float(np.max(np.abs(env.d.qpos[env.qadr]-a))))
    print("%-14s T=%5d  h0 %.3f -> %.3f (min %.3f)  maxdth %.3f  %s"%(name,env.T,hs[0],hs[-1],min(hs),md,"OK" if min(hs)>0.5 else "FALL"))
