import UnityPy, json
p=r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env=UnityPy.load(p)
for o in env.objects:
    if o.type.name=='AnimationClip':
        d=o.read()
        if d.m_Name=='R_Walking':
            mc=d.m_MuscleClip
            vd=mc.m_ValueArrayDelta
            print('value array len',len(vd),type(vd[0]))
            x=vd[0]; print('item attrs',[a for a in dir(x) if not a.startswith('_')])
            for a in [a for a in dir(x) if not a.startswith('_')]:
                v=getattr(x,a)
                print(' ',a, type(v).__name__, (repr(v)[:120]))
            print('index array len',len(mc.m_IndexArray),mc.m_IndexArray[:20])
            print('clip data len',len(mc.m_Clip.data), mc.m_Clip.data[:16])
            break
