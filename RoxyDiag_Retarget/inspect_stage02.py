import UnityPy, collections
p=r"C:\SAIRON\Roxy\Stage02_Animation_Player\RoxyCompare_Data"
env=UnityPy.load(p)
c=collections.Counter(str(o.type.name) for o in env.objects)
print(c.most_common(12))
clips=[]
for o in env.objects:
    if o.type.name=='AnimationClip':
        d=o.read(); clips.append((d.m_Name,o.path_id,d.m_Legacy,getattr(d,'m_AnimationType',None),len(d.m_MuscleClip.m_Clip.data) if False else 0))
print('clips',len(clips)); print(clips[:30])
