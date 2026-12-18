import json,re,pygltflib
sk=json.load(open('stage12_skeleton.json',encoding='utf-8'))['nodes']; g=pygltflib.GLTF2().load('roxanne_wolf.glb')
cs=open('ref/RoxyBoneMap.cs',encoding='utf-8-sig').read(); main=cs.split('public static readonly Dictionary<string, string> FbxToGlb')[1].split('};')[0]
pairs=re.findall(r'\{\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\}',main)
leaf={n['name']:k for k,n in sk.items()}
glbToFbx={}
for f,gl in pairs:
    glbToFbx.setdefault(gl,f)
links={}; bypair=0; byname=0; glb_names=set(n.name for n in g.nodes)
for n in g.nodes:
    nm=n.name
    if nm in glbToFbx and glbToFbx[nm] in leaf: t=leaf[glbToFbx[nm]]; bypair+=1
    elif nm in leaf: t=leaf[nm]; byname+=1
    else: continue
    links.setdefault(t,nm)
print('links unique',len(links),'bypair',bypair,'byname',byname)
print('same-name target linked?', sum(1 for t in links if t.split('/')[-1]==links[t]))
# among 119 asset paths
t=open(r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\W_Glamrock_Roxy_PounceAntic.anim",encoding='utf-8',errors='replace').read()
paths=set(re.findall(r'^    path: ([^\n]+)',t,re.M))
print('asset paths',len(paths),'asset_in_links',len(paths&set(links)),'asset-links',len(paths-set(links)),'links-asset',len(set(links)-paths))
print('asset-only sample',[p.split('/')[-1] for p in sorted(paths-set(links))][:15]); print('links-only',[p.split('/')[-1] for p in sorted(set(links)-paths)][:15])

