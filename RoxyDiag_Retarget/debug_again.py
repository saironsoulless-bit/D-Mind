exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
print('hips err',max(dist(all_src_world[k]['Armature/Hips'],curves['Armature/Hips'][k]) for k in range(12)))
print('all_src_world keys count',len(all_src_world), len(all_src_world[0]))
# check sample other bone predicted at k0
for pth in ['Armature/Hips','Armature/Hips/Spine','Armature/Hips/Left leg','Armature/Hips/Spine/Chest/Left Shoulder/Left Arm']:
    print(pth.split('/')[-1],np.round(all_src_world[0][pth],4),np.round(curves[pth][0],4),dist(all_src_world[0][pth],curves[pth][0]))
