import json, numpy as np, math
old=json.load(open('stage12_skeleton_old.json',encoding='utf-8-sig'))['nodes']; new=json.load(open('stage12_skeleton.json',encoding='utf-8'))['nodes']
def matq(m):
    m=np.array(m,float); tr=m[0,0]+m[1,1]+m[2,2]
    if tr>0:
        s=math.sqrt(tr+1)*2; w=.25*s; q=np.array([(m[2,1]-m[1,2])/s,(m[0,2]-m[2,0])/s,(m[1,0]-m[0,1])/s,w])
    else:
        i=int(np.argmax(np.diag(m))); j=(i+1)%3; k=(i+2)%3
        s=math.sqrt(max(0,1+m[i,i]-m[j,j]-m[k,k]))*2
        x=[0.,0.,0.]; x[i]=.25*s; x[j]=(m[j,i]+m[i,j])/s; x[k]=(m[k,i]+m[i,k])/s; w=(m[k,j]-m[j,k])/s
        q=np.array([x[0],x[1],x[2],w])
    return q/np.linalg.norm(q)
bad=0
for k,n in old.items():
    kk=n['path'].replace('ROXY_MASTER/','',1)
    if kk not in new: print('missing',kk); continue
    M=np.array(n['worldMatrix'])[:3,:3]; R=M/np.linalg.norm(M,axis=0)
    q1=matq(R); q2=np.array(new[kk]['worldRotation'])
    d=abs(float(np.dot(q1,q2)))
    ang=2*math.degrees(math.acos(min(1,d)))
    if ang>1 and bad<12: print('diff',round(ang,2),kk,'oldmatq',np.round(q1,3),'newFK',np.round(q2,3),'local',np.round(new[kk]['localRotation'],3)); bad+=1
print('bad count >1deg',bad)
for kk in ['Armature','Armature/Hips','Armature/Hips/Spine']:
    n=new[kk]; print(kk,'local',np.round(n['localRotation'],3),'FK world',np.round(n['worldRotation'],3),'old',np.round([x for x in old.values() if x['path'].replace('ROXY_MASTER/','',1)==kk][0]['localRotation'],3))

