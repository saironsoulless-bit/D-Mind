import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh",max_frames=3)
print("joints",len(m["joints"]))
for i,n in enumerate(m["joints"]):
    print(i,n,"parent",m["joints"][m["parents"][i]] if m["parents"][i]>=0 else None,"off",np.round(m["offsets"][i],1))
print("MAP", B.MAP["100STYLE"])
