import csv, math, io, sys, statistics as st
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
J=['Hips','Spine','Chest','Neck','Head','Left Shoulder','Right Shoulder','Left Arm','Right Arm','Left Elbow','Right Elbow','Left Hand','Right Hand']
def load(p):
    return {r['joint']:float(r['factMeanXDeg']) for r in csv.DictReader(open(p,encoding='utf-8'))}
A=load(r'C:\SAIRON\RoxyBase\Docs\FACTPOSE_3M_cmd0.csv')
L=load(r'C:\SAIRON\RoxyBase\Docs\FACTPOSE_3M_cmd1.csv')
R=load(r'C:\SAIRON\RoxyBase\Docs\FACTPOSE_3M_cmd2.csv')
def dist(X,Y): return {j:abs(X[j]-Y[j]) for j in J}
print('Средний вектор X (град) по 11 эп. на команду:')
print(f'{"joint":14s} {"REF_A":>8s} {"IDLE_L":>8s} {"IDLE_R":>8s} | |A-L| |A-R| |L-R|')
for j in J:
    print(f'{j:14s} {A[j]:8.2f} {L[j]:8.2f} {R[j]:8.2f} | {abs(A[j]-L[j]):5.2f} {abs(A[j]-R[j]):5.2f} {abs(L[j]-R[j]):5.2f}')
for nm,X,Y in [('A vs L',A,L),('A vs R',A,R),('L vs R',L,R)]:
    d=dist(X,Y); print(f'|{nm}|: mean={sum(d.values())/13:.2f}° median={st.median(list(d.values())):.2f}° max={max(d.values()):.2f}°')
# for reference: distance REF_A vs IDLE clip mean (from clip) 
rows=list(csv.DictReader(open(r'C:\SAIRON\RoxyBase\Docs\idle_clip.csv',encoding='utf-8')))
def clipmean(j):
    xs=[math.degrees(float(r[f'{j}_X'])) for r in rows[:-1]]
    return sum(xs)/len(xs)
cm={j:clipmean(j) for j in J}
print('\n|IDLE_clip_mean − REF_A| по суставам: ', {j:round(abs(cm[j]-A[j]),1) for j in J})
print('mean |clip_mean - REF_A| = %.2f'%(sum(abs(cm[j]-A[j]) for j in J)/13))
print('\nIDLE_L vs clip_mean: mean=%.2f°'%(sum(abs(L[j]-cm[j]) for j in J)/13))
print('IDLE_R vs mirror(clip_mean): mean=%.2f°'%(sum(abs(R[j]-(A[j] + (cm[j]-A[j]) if j not in ('Left Shoulder','Right Shoulder','Left Arm','Right Arm','Left Elbow','Right Elbow','Left Hand','Right Hand') else 0)) for j in J)/13))
