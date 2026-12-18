import UnityPy, json
from UnityPy.helpers import TypeTreeHelper
p=r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env=UnityPy.load(p)
for o in env.objects:
    if o.type.name=='AnimationClip':
        d=o.read()
        if d.m_Name=='R_Walking':
            mc=d.m_MuscleClip
            print('muscle attrs',[a for a in dir(mc) if not a.startswith('_')])
            for a in [a for a in dir(mc) if not a.startswith('_')]:
                v=getattr(mc,a)
                if isinstance(v,(int,float,str,bool,type(None))): print(a,repr(v)[:100])
                elif isinstance(v,list): print(a,'list',len(v))
                else: print(a,type(v))
            print('clip attrs', [a for a in dir(mc.m_Clip) if not a.startswith('_')])
            cc=mc.m_Clip
            for a in [a for a in dir(cc) if not a.startswith('_')]:
                v=getattr(cc,a)
                if isinstance(v,(int,float,str,bool,type(None))): print(' ',a,repr(v)[:120])
                elif isinstance(v,list): print(' ',a,'list',len(v), v[:6])
            # try to find rotation curves inside m_MuscleClip
            print('m_ValueArrayDelta?', hasattr(mc,'m_ValueArrayDelta'))
            break
