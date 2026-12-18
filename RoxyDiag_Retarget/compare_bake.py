import re, json
def read_curve_first(anim_path, want_path='Armature'):
    t=open(anim_path,encoding='utf-8',errors='replace').read()
    out={}
    for m in re.finditer(r'  - curve:\n(.*?)\n    path: ([^\n]+)', t, re.S):
        block=m.group(1); path=m.group(2)
        if path==want_path:
            vals=re.findall(r'value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}', block)
            times=re.findall(r'time: ([^\n]+)', block)
            return times, vals
    return None
a=r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim"
b=r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_R_Walking.anim"
ta,va=read_curve_first(a); tb,vb=read_curve_first(b)
print('R_Walking Armature keys',len(va),'first',va[:3],'last',va[-2:])
print('R_R_Walking Armature keys',len(vb),'first',vb[:3],'last',vb[-2:])
# read baked clip
def clip_from_baked(name):
    res={}; cur=None; bone=None
    with open(r"C:\SAIRON\Roxy\Docs\baked.txt") as f:
        for ln in f:
            if ln.startswith('CLIP '):
                if cur==name: break
                cur=ln[5:].strip(); continue
            if cur!=name: continue
            if ln.startswith('BONE '):
                bone=ln[5:].strip(); res[bone]=[]
            elif ln.startswith('Q ') and bone is not None:
                res[bone].append(tuple(map(float,ln[2:].split())))
            elif ln.startswith('END'): break
    return res
for nm in ['R_Walking','R_R_Walking']:
    r=clip_from_baked(nm); arm=r['Armature']
    print(nm,'baked bones',len(r),'Armature Qs',len(arm),'first',arm[:2],'last',arm[-1])
# compare baked W clip to wolf master anim
r=clip_from_baked('W_Glamrock_Roxy_PounceAntic')
print('baked W PounceAntic bones',len(r),'Armature keys',len(r.get('Armature',[])), 'first', r.get('Armature',[None])[0])
# disk wolf anim first path
c=r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\W_Glamrock_Roxy_PounceAntic.anim"
t=open(c,encoding='utf-8',errors='replace').read()
print('wolf anim has real path names?', 'path: Armature' in t, 'path lines sample', re.findall(r'path: ([^\n]+)', t)[:5])
print('keys in wolf anim:', t.count('        time: '))
