import UnityPy, json, math
p=r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env=UnityPy.load(p)
# map GO pid -> name
gon={}
for o in env.objects:
    if o.type.name=='GameObject':
        gon[o.path_id]=o.read().m_Name
# clip names
clips={}
for o in env.objects:
    if o.type.name=='AnimationClip':
        d=o.read()
        clips[d.m_Name]=(o,d)
print(len(clips))
for nm in ['R_Walking','R_R_Walking','W_Roxy_Idle_LOOP','W_Roxy_Idle_LOOP_add']:
    o,d=clips[nm]
    print('==',nm,'path_id',o.path_id,'attrs:')
    for a in ('m_Name','m_Legacy','m_AnimationType','m_SampleRate','m_WrapMode','m_Compressed','m_EditorCurves','m_EulerCurves','m_FloatCurves','m_PositionCurves','m_RotationCurves','m_ScaleCurves','m_MuscleClip','m_PPtrCurves','m_HasGenericRootTransform','m_HasMotionFloatCurves'):
        v=getattr(d,a,None)
        if isinstance(v,list): print(' ',a,'len',len(v))
        elif isinstance(v,(int,float,str,bool,type(None))): print(' ',a,repr(v)[:100])
        else: print(' ',a,type(v))
    # clip bindings?
    cb=d.m_ClipBindingConstant
    print('  ClipBinding attrs',[a for a in dir(cb) if not a.startswith('_')])
    print('  genericBindings',len(cb.genericBindings),'pptrCurveMapping',len(cb.pptrCurveMapping))
    if cb.genericBindings:
        gb=cb.genericBindings[0]
        print('  binding sample',gb, [a for a in dir(gb) if not a.startswith('_')])
        print('  bindings first 8:',[(getattr(b,'path',None),getattr(b,'attribute',None),getattr(b,'typeID',None)) for b in cb.genericBindings[:8]])
import numpy as np
# inspect rotation curves
o,d=clips['R_Walking']
rc=d.m_RotationCurves
print('m_RotationCurves first type',type(rc),len(rc))
q=rc[0]
print('curve attrs',[a for a in dir(q) if not a.startswith('_')])
print('path',q.path)
cr=q.curve
print('curve attrs',[a for a in dir(cr) if not a.startswith('_')])
print('keys',cr.m_Curve[:2] if hasattr(cr,'m_Curve') else None)
