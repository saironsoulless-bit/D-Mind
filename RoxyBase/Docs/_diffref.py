import csv, math, io, sys, statistics as st
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
J=['Hips','Spine','Chest','Neck','Head','Left Shoulder','Right Shoulder','Left Arm','Right Arm','Left Elbow','Right Elbow','Left Hand','Right Hand']
def load_ref(path):
    d={}
    for l in open(path,encoding='utf-8'):
        if l.startswith('#') or 'parent=' not in l: continue
        for n in J:
            if l.startswith(n+' '):
                p=l[len(n)+1:].split('|')[0].strip().split()
                d[n]=[float(x) for x in p[:3]]
                break
    return d
A=load_ref(r'C:\SAIRON\RoxyBase\Docs\ref_pose.log')
# idle clip frame 0 and frame means
rows=list(csv.DictReader(open(r'C:\SAIRON\RoxyBase\Docs\idle_clip.csv',encoding='utf-8')))
def clipvec(r):
    return {j:[float(r[f'{j}_{a}']) for a in 'XYZ'] for j in J}
f0=clipvec(rows[0])
# per-joint diff A vs clip frame 0 (X only = sagittal, and max over axes)
print('A vs IDLE_clip(f=0): по суставам (град)')
tot=[]
for j in J:
    dx=math.degrees(A[j][0]-f0[j][0]); dy=math.degrees(A[j][1]-f0[j][1]); dz=math.degrees(A[j][2]-f0[j][2])
    tot.append(abs(dx))
    print(f'  {j:14s} dX={dx:+7.2f}  dY={dy:+7.2f}  dZ={dz:+7.2f}')
print('median |dX| = %.2f град'%st.median(tot))
# clip movement amplitude per joint (X) over loop
print('\nамплитуда IDLE-клипа по X (град):')
for j in J:
    xs=[math.degrees(float(r[f'{j}_X'])) for r in rows]
    print(f'  {j:14s} ampX={max(xs)-min(xs):6.2f}  min={min(xs)*57.2958:7.2f} max={max(xs)*57.2958:7.2f}')
