import sys, os, math, re
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
QW=np.load(os.path.join(BC,'q_rest_work.npy'))
SRC=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_pos.xml')
SRC2=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain.xml')
def make_xml(thresh_deg, out, kv_scale=1.0):
    # rebuild from pos xml with given threshold
    s=open(SRC,encoding='utf-8').read()
    pat=re.compile(r'<position name="act_([A-Za-z0-9_]+)" joint="([^"]+)" kp="([^"]+)" kv="([^"]+)" ctrlrange="([^"]+)" ctrllimited="true" forcelimited="true" forcerange="([^"]+)"/>')
    def repl(m):
        nm,joint,kp,kv,cr,fr=m.group(1),m.group(2),float(m.group(3)),float(m.group(4)),m.group(5),m.group(6)
        fmax=abs(float(fr.split()[1])); kpn=fmax/math.radians(thresh_deg); kvn=kv*math.sqrt(kpn/kp)*kv_scale
        return '<position name="act_%s" joint="%s" kp="%.6f" kv="%.6f" ctrlrange="%s" ctrllimited="true" forcelimited="true" forcerange="%s"/>'%(nm,joint,kpn,kvn,cr,fr)
    s2,n=pat.subn(repl,s); open(out,'w',encoding='utf-8').write(s2); return n
import roxy_model
from track_env import RoxyTrackEnv
def hold(xml, reflex=0.3, seconds=5.0, label=''):
    roxy_model.POS_XML=xml
    env=RoxyTrackEnv()
    if reflex>0:
        r=env.ensure_reflex(True,True); r.spring*=reflex; r.damper*=reflex; r.vest_k*=reflex
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
    n=0; hs=[]
    for k in range(int(seconds*30)):
        env.step(np.clip(QW,env.lo,env.hi)); n+=1; hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    return n/30, min(hs), env.d.qpos[1]
print('ORIGINAL pos xml: reflex .3 ->', hold(SRC,0.3,label='orig'), flush=True)
for th in (3.0,5.0,10.0,15.0):
    out=os.path.join(BC,'_tmp_th%.0f.xml'%th); make_xml(th,out)
    print('THRESH %.0f deg: reflex .3 -> surv %.2f s h_min %.3f h_end %.3f'%(th,*hold(out,0.3)), flush=True)
