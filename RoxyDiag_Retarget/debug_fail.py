# Patch validate_all to dump diagnostics for failing legs/hands
exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
for target_leaf in ['Left Toe','Left Foot','Left Knee','Left leg','Left Hand','Left Index 1','Left Arm','Left Shoulder','Spine','Chest','Head','Left Ear']:
    n=tgt_by_leaf[target_leaf]; p=n['path']; k=0
    a=curves.get(p); pr=all_src_world[k][p]
    # source link
    tis=[ti for ti,tn in links if tn['path']==p]
    print('--',target_leaf,'path',p,'link?',len(tis),'asset?',a is not None)
    print('   rest local',np.round(n['localRotation'],4),'pred local',np.round(pr,4),'asset k0',np.round(a[k],4) if a is not None else None,'err',dist(pr,a[k]) if a is not None else None)
    if tis:
        ti=tis[0]; print('   src name',g.nodes[ti].name,'rest',np.round(restq[ti],4),'rot-anim?',any(c.target.node==ti and c.target.path=='rotation' for c in an.channels))
