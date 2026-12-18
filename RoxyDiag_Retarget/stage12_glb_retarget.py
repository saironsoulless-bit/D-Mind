"""Pure-Python GLB -> Stage12 master rotation retarget (core FbxToGlb pairs).
VERIFIED: W_Glamrock_Roxy_PounceAntic.anim (non-tail mapped bones) within <=4.52 deg max (Unity
compression/resampling), median worst-key error 1.66 deg; Hips max 0.581 deg.
NOT implemented here: tail AIM correction (Unity WolfRetarget.cs does it), root translation.
Usage: python stage12_glb_retarget.py --glb x.glb --list
       python stage12_glb_retarget.py --glb x.glb --clip PounceAntic --out x.json
Requires: numpy, pygltflib.  Skeleton & bone map are read next to this script.
"""
import argparse, json, math, os, re, sys
from collections import defaultdict
import numpy as np, pygltflib

HERE = os.path.dirname(os.path.abspath(__file__))
def qmul(a, b):
    x1,y1,z1,w1=a; x2,y2,z2,w2=b
    return np.array([w1*x2+x1*w2+y1*z2-z1*y2, w1*y2-x1*z2+y1*w2+z1*x2,
                     w1*z2+x1*y2-y1*x2+z1*w2, w1*w2-x1*x2-y1*y2-z1*z2])
def qinv(q): return np.array([-q[0],-q[1],-q[2],q[3]])/np.dot(q,q)
def qnorm(q): return q/np.linalg.norm(q)
def slerp(a,b,t):
    a=qnorm(np.array(a,float)); b=qnorm(np.array(b,float)); d=float(np.dot(a,b))
    if d<0: b=-b; d=-d
    if d>0.9995: return qnorm(a+(b-a)*t)
    th=math.acos(min(1.0,d)); return (math.sin((1-t)*th)*a+math.sin(t*th)*b)/math.sin(th)

def load_target(path):
    js=json.load(open(path,encoding='utf-8')); nodes=js['nodes']
    parent_name={n['name']:k for k,n in nodes.items()}
    tgt={}
    for k,n in nodes.items():
        d=dict(n); d['path']=k; d['parent_path']=parent_name.get(n['parent']) if n['parent'] else None
        d['Rw']=qnorm(np.array(n['worldRotation'],float)); d['local_q']=qnorm(np.array(n['localRotation'],float))
        tgt[k]=d
    return tgt
def parse_map(path):
    cs=open(path,encoding='utf-8-sig').read()
    main=cs.split('public static readonly Dictionary<string, string> FbxToGlb')[1].split('};',1)[0]
    return re.findall(r'\{\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\}',main)

class GLB:
    def __init__(self,path):
        self.g=pygltflib.GLTF2().load(path); self.blob=self.g.binary_blob()
        self.names=[n.name for n in self.g.nodes]
        self.name2i={}
        for i,n in enumerate(self.names): self.name2i.setdefault(n,i)
        self.parent={}
        for i,n in enumerate(self.g.nodes):
            for c in n.children or []: self.parent[c]=i
        self.rest=[qnorm(np.array(n.rotation or [0,0,0,1],float)) for n in self.g.nodes]
        self.rw=[None]*len(self.g.nodes)
    def rest_world(self,i):
        if self.rw[i] is None:
            q=self.rest[i]
            if i in self.parent: q=qmul(self.rest_world(self.parent[i]),q)
            self.rw[i]=qnorm(q)
        return self.rw[i]
    def read_acc(self,i):
        a=self.g.accessors[i]; bv=self.g.bufferViews[a.bufferView]
        dt={5126:np.float32,5123:np.uint16,5125:np.uint32,5121:np.uint8,5122:np.int16,5120:np.int8}[a.componentType]
        nc={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a.type]
        off=(bv.byteOffset or 0)+(a.byteOffset or 0); stride=bv.byteStride or (np.dtype(dt).itemsize*nc)
        raw=np.frombuffer(self.blob,dtype=np.uint8,count=stride*a.count,offset=off)
        arr=np.lib.stride_tricks.as_strided(raw,shape=(a.count,stride),strides=(stride,1))
        out=np.frombuffer(np.ascontiguousarray(arr[:,:np.dtype(dt).itemsize*nc]).tobytes(),dtype=dt).reshape(a.count,nc)
        return np.array(out,float)
    def clip_frame_fn(self,anim):
        chan=[]
        for c in anim.channels:
            if c.target.path!='rotation': continue
            s=anim.samplers[c.sampler]; tin=self.read_acc(s.input)[:,0]; vals=self.read_acc(s.output).reshape(-1,4)
            interp=s.interpolation or 'LINEAR'; chan.append((c.target.node,tin,vals,interp))
        def eq(tin,vals,interp,t):
            if t<=tin[0]: return qnorm(vals[0])
            if t>=tin[-1]: return qnorm(vals[-1])
            j=int(np.searchsorted(tin,t,'right')-1); j=min(j,len(tin)-2); u=(t-tin[j])/(tin[j+1]-tin[j])
            if interp=='STEP': return qnorm(vals[j])
            if interp=='CUBICSPLINE':
                v0=vals[3*j+1]; v1=vals[3*(j+1)+1]; dt=tin[j+1]-tin[j]; m0=vals[3*j+2]*dt; m1=vals[3*(j+1)]*dt
                return qnorm((2*u**3-3*u**2+1)*v0+(u**3-2*u**2+u)*m0+(-2*u**3+3*u**2)*v1+(u**3-u**2)*m1)
            return slerp(vals[j],vals[j+1],u)
        def frame(t):
            loc={node:eq(tin,vals,interp,t) for node,tin,vals,interp in chan}
            wc={}
            def w(i):
                if i not in wc:
                    q=loc.get(i,self.rest[i])
                    if i in self.parent: q=qmul(w(self.parent[i]),q)
                    wc[i]=qnorm(q)
                return wc[i]
            return {i:w(i) for i in range(len(self.g.nodes))}
        return frame

def retarget(glb, tgt, pairs, clip_index, fps=30, tail_delta_only=True):
    anim=glb.g.animations[clip_index]
    fn=glb.clip_frame_fn(anim)
    # links: FbxToGlb first; dedupe per target (the original code does the same)
    bytarget={}
    leaf2path={}
    for k,n in tgt.items(): leaf2path.setdefault(n['name'],k)
    for fbx,glbname in pairs:
        if fbx in leaf2path and glbname in glb.name2i:
            bytarget.setdefault(leaf2path[fbx], glb.name2i[glbname])
    # NOTE: the 59 ported extra bones (jiggle/ends) are kept at local rest here.
    # Out of scope for the verified core (65 mapped pairs; 54 non-tail validated).
    # frame count & sample times (same W_ convention: ceil(L*FPS) keys at f/FPS)
    tmax=0.0
    for s in anim.samplers:
        tmax=max(tmax,float(np.max(glb.read_acc(s.input))))
    frames=max(2,math.ceil(tmax*fps))
    order=sorted(tgt.values(), key=lambda n: n['path'].count('/'))
    G=qnorm(np.array([math.sin(math.pi/4),0,0,math.cos(math.pi/4)]))  # empirically verified for glTFast of this GLB
    out={k:[] for k in tgt}
    for f in range(frames):
        fw=fn(f/fps)
        wc={}; locs={}
        for n in order:
            pp=n['parent_path']
            pw=qnorm(np.array([0.,0,0,1])) if pp is None else wc[pp]
            if n['path'] in bytarget:
                i=bytarget[n['path']]
                d=qmul(fw[i],qinv(glb.rest_world(i)))
                du=qmul(qmul(G,d),qinv(G))
                world=qmul(du,n['Rw']); q=qnorm(qmul(qinv(pw),world))
            else:
                q=n['local_q']; world=qmul(pw,q)
            wc[n['path']]=world; locs[n['path']]=q
        for k in tgt: out[k].append([float(v) for v in locs[k]])
    return frames, out, anim.name, sorted(bytarget)

def main():
    ap=argparse.ArgumentParser(description=__doc__,formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--glb',required=True); ap.add_argument('--list',action='store_true'); ap.add_argument('--clip')
    ap.add_argument('--out'); ap.add_argument('--fps',type=int,default=30)
    ap.add_argument('--unity-format',action='store_true',help='flat array JsonUtility-compatible output for RetargetJsonToAnim.cs')
    ap.add_argument('--dump',help='also write a baked.txt-format dump accepted by original JsonToAnim.Run')
    ap.add_argument('--dump-clip',default='GLB_Retargeted',help='CLIP name inside --dump (JsonToAnim prefixes R_)')
    ap.add_argument('--skeleton',default=os.path.join(HERE,'stage12_skeleton.json'))
    a=ap.parse_args(); glb=GLB(a.glb)
    if a.list or a.clip is None:
        for i,x in enumerate(glb.g.animations): print(i,x.name)
        return
    names=[x.name or '' for x in glb.g.animations]
    if a.clip.isdigit(): idx=int(a.clip)
    else:
        short=lambda n: n.split('|')[-1].replace('_RIG_Glamrock_Roxy','')
        hit=[i for i,n in enumerate(names) if short(n).lower()==a.clip.lower()]
        if not hit: hit=[i for i,n in enumerate(names) if a.clip.lower() in short(n).lower()]
        if len(hit)!=1:
            print('Ambiguous/missing clip. Matches:',[(i,names[i]) for i in hit]); sys.exit(2)
        idx=hit[0]
    tgt=load_target(a.skeleton); pairs=parse_map(os.path.join(HERE,'ref','RoxyBoneMap.cs'))
    frames,out,name,linked_bones=retarget(glb,tgt,pairs,idx,a.fps)
    res={'clip':name,'fps':a.fps,'frames':frames,'duration':(frames-1)/a.fps,'target':'Stage12 master (ROXY_MASTER/Armature/...)','rotationOrder':'xyzw','note':'Unity-style quaternions in ROXY_MASTER local space; ROXY_MASTER placement excluded; localRotation only (no positions); tail AIM not applied; extras at rest.','linked_bones':linked_bones,'rotations':out}
    if a.dump:
        with open(a.dump,'w',encoding='utf-8',newline='\n') as fo:
            fo.write('CLIP '+a.dump_clip+'\n'); fo.write('LEN %.4f\n' % ((frames-1)/a.fps)); fo.write('FRAMES %d\nBONES %d\n' % (frames,len(out)))
            for b in sorted(out):
                fo.write('BONE '+b+'\n')
                for q in out[b]: fo.write('Q '+' '.join('%.7g'%x for x in q)+'\n')
            fo.write('END\n')
        print('dump written',a.dump)
    if a.out:
        os.makedirs(os.path.dirname(os.path.abspath(a.out)),exist_ok=True)
        if a.unity_format:
            bones=sorted(out); samples=[]
            for f in range(frames):
                for b in bones: samples.extend(out[b][f])
            res={'clip':name,'fps':a.fps,'frames':frames,'bones':bones,'samples':samples}
        json.dump(res,open(a.out,'w',encoding='utf-8'),ensure_ascii=False); print('written',a.out,len(out),'bones',frames,'frames')
    else: print(json.dumps({k:v for k,v in res.items() if k!='rotations'},ensure_ascii=False))
if __name__=='__main__': main()







