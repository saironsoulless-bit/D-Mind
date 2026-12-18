import json,re,numpy as np,math
sk=json.load(open('stage12_skeleton.json',encoding='utf-8'))['nodes']
cs=open('ref/RoxyBoneMap.cs',encoding='utf-8-sig').read(); main=cs.split('public static readonly Dictionary<string, string> FbxToGlb')[1].split('};')[0]
pairs=re.findall(r'\{\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\}',main)
namepath={n['name']:k for k,n in sk.items()}
t=open(r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\W_Glamrock_Roxy_PounceAntic.anim",encoding='utf-8',errors='replace').read()
curves={}
for b in t.split('  - curve:')[1:]:
    pm=re.search(r'\n    path: ([^\n]+)',b)
    if pm: curves[pm.group(1)]=np.array([list(map(float,x)) for x in re.findall(r'value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}',b)])
mapped={namepath.get(f) for f,_ in pairs}
A=set(curves); print('curves',len(A),'mapped targets',len(mapped),'mapped_in_A',len(mapped&A),'extras in A',len(A-mapped))
def ang(a,b): return 2*math.degrees(math.acos(min(1,abs(float(np.dot(a,b)/np.linalg.norm(a)/np.linalg.norm(b))))))
for pth in list(A-mapped)[:8]:
    n=sk[pth]; a=curves[pth]; rest=np.array(n['localRotation']);
    print(pth.split('/')[-1],'asset const?',round(max(ang(a[0],x) for x in a),2),'asset[0]-rest',round(ang(a[0],rest),2),'src?',sk[pth]['name'])
# mapped animations difference: for extras matplotlib no. Check whether asset curves equal rest local const for all extras
const=0; vary=0
for p in A-mapped:
    a=curves[p]; rest=np.array(sk[p]['localRotation'])
    if max(ang(a[0],x) for x in a)<0.01: const+=1
    else: vary+=1
print('extras const',const,'vary',vary)
print('sample varying extras?', [p.split('/')[-1] for p in list(A-mapped) if max(ang(curves[p][0],x) for x in curves[p])>=0.01][:15])

