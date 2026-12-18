exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
for leaf in ['Armature/Hips','Armature/Hips/Spine','Armature/Hips/Spine/Chest/Left Shoulder/Left Arm','Armature/Hips/Spine/Chest/Left Shoulder/Left Arm/Left Elbow','Armature/Hips/Spine/Chest/Left Shoulder/Left Arm/Left Elbow/Left Hand','Armature/Hips/Spine/Chest/Left Shoulder/Left Arm/Left Elbow/Left Hand/Left Index 1','Armature/Hips/Left leg/Left Knee/Left Foot','Armature/Hips/Left leg/Left Knee/Left Foot/Left Toe']:
    p=leaf
    if p not in curves: print('no curve',p); continue
    e=[dist(all_src_world[k][p],curves[p][k]) for k in range(len(curves[p]))]
    print(p.split('/')[-1], [round(x,2) for x in e])
# inspect channels for toe & hand & arm & elbow
for nm in ['L_Toe_jnt_069_105','L_Wrist_jnt_037_56','L_Shoulder_jnt_035_54','L_Elbow_jnt_036_55']:
    i=name2idx[nm]; ch=[(c.target.path, an.samplers[c.sampler].interpolation) for c in an.channels if c.target.node==i]
    print(nm,'i',i,'parent',g.nodes[parent[i]].name if i in parent else None,'channels',ch)
    for c in an.channels:
        if c.target.node==i and c.target.path=='rotation':
            s=an.samplers[c.sampler]; tin=read_acc(s.input).ravel(); vals=read_acc(s.output).reshape(-1,4)
            print('  times',np.round(tin,4)[:5],'..',round(float(tin[-1]),4),'keys',len(tin),'first vals',np.round(vals[:4],3))
