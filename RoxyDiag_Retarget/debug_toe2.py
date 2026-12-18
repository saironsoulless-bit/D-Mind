exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
ff=fframe(0.0); print('type frame',type(ff))
p='Armature/Hips/Left leg/Left Knee/Left Foot'; pt='Armature/Hips/Left leg/Left Knee/Left Foot/Left Toe'
for nm in ['L_Ankle_jnt_068_104','L_Toe_jnt_069_105']:
    i=name2idx[nm]; print(nm,'rest local',np.round(restq[i],4),'restworld',np.round(wr(i),4),'poseworld',np.round(ff[i],4),'delta',np.round(qmul(ff[i],qinv(wr(i))),4))
print('target rest world foot',tgt[p]['Rw'],'toe',tgt[pt]['Rw'],'local toe',tgt[pt]['localRotation'])
print('pred foot',all_src_world[0][p],'pred toe',all_src_world[0][pt],'asset toe',curves[pt][0])
# compute deltas duplicated individually
G=qmul(np.array([math.sin(math.pi/4),0,0,math.cos(math.pi/4)]),np.array([0.,0,0,1]))
for leaf,srcn in [('Left Foot','L_Ankle_jnt_068_104'),('Left Toe','L_Toe_jnt_069_105')]:
    n=tgt_by_leaf[leaf]; i=name2idx[srcn]; d=qmul(ff[i],qinv(wr(i))); du=qmul(qmul(G,d),qinv(G)); print(leaf,'du',np.round(du,4),'world=du*Rw',np.round(qmul(du,n['Rw']),4))

