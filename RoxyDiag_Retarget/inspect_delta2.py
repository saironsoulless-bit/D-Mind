import UnityPy, json
p=r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env=UnityPy.load(p)
for o in env.objects:
    if o.type.name=='AnimationClip':
        d=o.read()
        if d.m_Name=='R_Walking':
            mc=d.m_MuscleClip
            print('m_Clip attrs',[a for a in dir(mc.m_Clip) if not a.startswith('_')])
            for a in [a for a in dir(mc.m_Clip) if not a.startswith('_')]:
                v=getattr(mc.m_Clip,a)
                print(' ',a,type(v).__name__, len(v) if hasattr(v,'__len__') else v)
            break
