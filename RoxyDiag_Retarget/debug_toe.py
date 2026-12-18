exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
import math
def chan(nm,path):
    for c in an.channels:
        if g.nodes[c.target.node].name==nm and c.target.path==path:
            s=an.samplers[c.sampler]; return read_acc(s.input).ravel(),read_acc(s.output).reshape(-1,4)
    return None
for nm in ['L_Toe_jnt_069_105','L_Elbow_jnt_036_55','L_Ankle_jnt_068_104']:
    tin,vals=chan(nm,'rotation')
    print(nm,'times',np.round(tin,4)); print(' quats first/last',np.round(vals[0],4),np.round(vals[-1],4),'ptp',np.ptp(vals,axis=0).round(4))
    i=name2idx[nm]; f0=frame(0.0); fmid=frame(0.2)
    print(' rest',np.round(restq[i],3),'pose0',np.round(f0[i],3),'pose.2',np.round(fmid[i],3))
