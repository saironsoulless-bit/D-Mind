exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
print('Spine Rw',tgt['Armature/Hips/Spine']['Rw'],'local',tgt['Armature/Hips/Spine']['localRotation'])
a=curves['Armature/Hips/Spine'][0]
print('pred spine k0',all_src_world[0]['Armature/Hips/Spine'],'asset',a)
# recalc direct independent for Spine using target formulas
p='Armature/Hips/Spine'; n=tgt[p]; ti=name2idx['Spine_jnt_04_9']; fw=fframe(0.0)
d=qmul(fw[ti],qinv(wr(ti))); G=np.array([math.sin(math.pi/4),0,0,math.cos(math.pi/4)]); du=qmul(qmul(G,d),qinv(G))
wsp=qmul(du,n['Rw']); print('wsp',wsp)
# target parent world predicted
par=tgt['Armature/Hips']; wpar=qmul(qmul(qmul(G,qmul(fframe(0.0)[name2idx['Root_jnt_03_8']],qinv(wr(name2idx['Root_jnt_03_8'])))),qinv(G)),par['Rw']); print('wpar',wpar)
local=qmul(qinv(wpar),wsp); print('local recalculated',local,'dist to asset',dist(local,a))
print('stored pred spine',all_src_world[0][p], 'dist',dist(all_src_world[0][p],a))
