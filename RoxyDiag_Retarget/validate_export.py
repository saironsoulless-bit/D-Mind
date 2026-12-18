import json, re, numpy as np, math
def parse_anim(path):
    t=open(path,encoding='utf-8',errors='replace').read(); curves={}
    for b in t.split('  - curve:')[1:]:
        pm=re.search(r'\n    path: ([^\n]+)',b)
        if pm: curves[pm.group(1)]=np.array([list(map(float,x)) for x in re.findall(r'value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}',b)])
    return curves
def dist(a,b): return 2*math.degrees(math.acos(min(1.0,abs(float(np.dot(a,b)/np.linalg.norm(a)/np.linalg.norm(b))))))
outdir='validated_out'; report={}
for clip,anim in [('W_Glamrock_Roxy_PounceAntic','W_Glamrock_Roxy_PounceAntic'),('W_Roxy_Idle_LOOP','W_Roxy_Idle_LOOP')]:
    js=json.load(open(f'{outdir}/{clip}.core.json',encoding='utf-8')); rot=js['rotations']; curves=parse_anim(fr'C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\{anim}.anim')
    bones={}
    for p in js['linked_bones']:
        a=curves.get(p)
        if a is None: continue
        v=rot[p]; errs=[dist(v[i],a[i]) for i in range(len(a))]
        leaf=p.split('/')[-1]; grp='tail' if (leaf.startswith('Tail ') or leaf.startswith('TailF_')) else 'non_tail'
        bones.setdefault(grp,{})[leaf]=dict(max_deg=round(max(errs),4),mean_deg=round(float(np.mean(errs)),4))
    stats={}; robust={}
    for grp,d in bones.items():
        arr=sorted(x['max_deg'] for x in d.values()); stats[grp]=dict(n=len(d),max_deg=max(arr),median_of_max_deg=float(np.median(arr)),p95_max_deg=float(np.percentile(arr,95)),over_1deg=sum(1 for x in arr if x>1),worst=sorted(d.items(), key=lambda kv:-kv[1]['max_deg'])[:8])
        good=[x for x in arr if x<=5]; robust[grp]={'inliers_le5deg':len(good), 'max_deg':max(good) if good else None, 'median_of_max_deg':float(np.median(good)) if good else None}
        print(clip,grp,stats[grp]['n'],stats[grp]['max_deg'],robust[grp])
    report[clip]=dict(frames=js['frames'],fps=js['fps'],compared=sum(len(v) for v in bones.values()),stats=stats,robust=robust)
json.dump(report,open('validation_report.json','w',encoding='utf-8'),indent=1,ensure_ascii=False)


