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
rows=list(csv.DictReader(open(r'C:\SAIRON\RoxyBase\Docs\idle_clip.csv',encoding='utf-8')))
N=len(rows)  # 241 (0..240), period 240 frames
print('frames',N, 'len', rows[-1]['t_s'])
# амплитуда и среднее отклонение от REF_A по X (град)
print('\nIDLE-клип: амплитуда X и средн|X(t) − REF_A|, град:')
tot_mean=[]
for j in J:
    xs=[math.degrees(float(r[f'{j}_X'])) for r in rows[:-1]]
    amp=max(xs)-min(xs)
    dev=[abs(x-math.degrees(A[j][0])) for x in xs]
    tot_mean.append(sum(dev)/len(dev))
    print(f'  {j:14s} ampX={amp:6.2f}  mean|X−A|={sum(dev)/len(dev):6.2f}')
print('\nСРЕДНЕЕ по 13 суставам mean|X(t)−REF_A| = %.2f град'%(sum(tot_mean)/13))
# то же по всем осям (X,Y,Z) — для полноты
allax=[]
for j in J:
    for a,ai in zip('XYZ',range(3)):
        vals=[math.degrees(float(r[f'{j}_{a}'])) for r in rows[:-1]]
        dev=[abs(x-math.degrees(A[j][ai])) for x in vals]
        allax.append(sum(dev)/len(dev))
print('СРЕДНЕЕ по 39 осям mean|angle−REF_A| = %.2f град'%(sum(allax)/len(allax)))
