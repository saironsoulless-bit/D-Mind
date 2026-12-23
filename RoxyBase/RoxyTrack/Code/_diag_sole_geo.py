import json, numpy as np
sk=json.load(open("roxy_skeleton.json",encoding="utf-8"))
c=json.load(open("roxy_colliders.json",encoding="utf-8"))
S=29.2734
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
def qc(q): return np.array([-q[0],-q[1],-q[2],q[3]])
for b in ("Left Foot","Right Foot","Left Toe","Right Toe"):
    p=np.array(sk[b]["worldPos"]); q=np.array(sk[b]["worldQuat"])
    col=c[b]
    print("==",b,"worldPos",np.round(p,3),"quat",np.round(q,3),"ncols",len(col),set(x["type"] for x in col))
    if col[0]["type"]=="sphere":
        cen=np.array([x["center"] for x in col])*S; rad=col[0]["radius"]*S
        w=np.array([p+qrot(q,e) for e in cen]); loc=np.array([qrot(qc(q),e) for e in cen])
        print("  radius",round(rad,4),"world bbox",np.round(w.min(0),3),np.round(w.max(0),3))
        print("  local bbox",np.round(loc.min(0),3),np.round(loc.max(0),3))
    else:
        x=col[0]; print("  capsule",{k:round(v,5) for k,v in x.items() if isinstance(v,(int,float))})
        cen=np.array(x["center"])*S; print("  center local",np.round(cen,3),"height*S",round(x["height"]*S,3),"radius*S",round(x["radius"]*S,3),"dir",x["direction"])
        # endpoints along direction axis
        d=np.zeros(3); d[x["direction"]]=1
        a=cen-d*(x["height"]*S/2); bb=cen+d*(x["height"]*S/2)
        print("  ends local",np.round(a,3),np.round(bb,3),"world",np.round(p+qrot(q,a),3),np.round(p+qrot(q,bb),3))
