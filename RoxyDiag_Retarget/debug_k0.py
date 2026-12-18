exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
for leaf in ['Armature/Hips/Spine/Chest/Left Shoulder/Left Arm/Left Elbow','Armature/Hips/Spine/Chest/Left Shoulder/Left Arm/Left Elbow/Left Hand','Armature/Hips/Left leg/Left Knee/Left Foot/Left Toe']:
    p=leaf; a=curves[p]; rest=np.array(tgt[p]['localRotation'])
    print(p.split('/')[-1],'rest',np.round(rest,4),'asset k0',np.round(a[0],4),'const?',np.max([dist(a[0],x) for x in a]),'vs rest',dist(a[0],rest))
# list bones with large error at k0
bad=[]
for p in sorted(common):
    e=dist(all_src_world[0][p],curves[p][0]);
    if e>1: bad.append((e,p))
print('bad@k0',len(bad))
for e,p in bad: print(round(e,2), p.split('/')[-1], 'const?',round(max(dist(curves[p][0],x) for x in curves[p]),3))
