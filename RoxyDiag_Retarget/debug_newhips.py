exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
p='Armature/Hips'; print('rest target',tgt[p]['Rw'],tgt[p]['localRotation']); print('pred',all_src_world[0][p],'asset',curves[p][0]); print('dist',max(dist(all_src_world[k][p],curves[p][k]) for k in range(12)))
print('src fw Hips at 0',np.round(fframe(0.0)[name2idx['Root_jnt_03_8']],4),'rest',np.round(wr(name2idx['Root_jnt_03_8']),4))
arm=tgt['Armature']; print('arm R',arm['Rw'],'arm worldrot',arm.get('worldRotation'))
