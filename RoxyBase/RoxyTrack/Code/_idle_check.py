import sys, numpy as np, csv, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
man=list(csv.DictReader(open(ROOT+r'\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
row=[r for r in man if r['clip_id']=='SomaUniform/221125/neutral_idle_loop_001/A073'][0]
print(json.dumps(row,ensure_ascii=False)[:400])
d=np.load(row['npz'],allow_pickle=True)
print('keys',[k for k in d.files][:15])
for k in ('root_pos','local_quat','world_pos','world_quat','frames','fps','src_fps'):
    if k in d.files: print(' ',k,np.asarray(d[k]).shape, np.asarray(d[k]).dtype)
rp=np.asarray(d['root_pos']); print('root_pos T=%d first %s last %s'%(len(rp),np.round(rp[0],3),np.round(rp[-1],3)))
# loop check: frames differ from frame0
lq=np.asarray(d['local_quat'])
diff=np.abs(lq-lq[0]).mean(axis=(1,2))
print('mean|local_quat[t]-local_quat[0]|: t=1 %.5f, mid %.5f, max %.5f, last %.5f'%(diff[1],diff[len(diff)//2],diff.max(),diff[-1]))
print('root xz drift: max %.3f end %.3f'%(np.abs(rp[:,0]-rp[0,0]).max()+np.abs(rp[:,2]-rp[0,2]).max(), np.hypot(rp[-1,0]-rp[0,0],rp[-1,2]-rp[0,2])))
print('root y range %.3f..%.3f'%(rp[:,1].min(),rp[:,1].max()))
