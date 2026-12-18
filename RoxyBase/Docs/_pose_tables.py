import csv
def load(p):
    d={}
    with open(p,encoding='utf-8-sig') as f:
        r=csv.DictReader(f)
        for row in r:
            d[(row['joint'],row['axis'])]=(float(row['factMeanDeg']),float(row['refDeg']),float(row['diffDeg']),int(row['frames']),row['refIdx'])
    return d
A=load(r'C:\SAIRON\RoxyBase\Docs\POSEMEANS_RAN21c_10M_REF0.csv')
B=load(r'C:\SAIRON\RoxyBase\Docs\POSEMEANS_RAN21c_10M_REF1.csv')
joints=[]
for (j,ax) in A:
    if j not in joints: joints.append(j)
print('=== ФАКТ A (среднее, 11 эп.) vs ЭТАЛОН A (град) ===')
print('joint | axis | факт° | эталон° | diff°')
for j in joints:
    for ax in ['X','Y','Z']:
        f,r,d,fr,_=A[(j,ax)]
        print(f'{j:14s} {ax} {f:9.2f} {r:9.2f} {d:+8.2f}')
print()
print('=== ФАКТ B vs ЭТАЛОН B (град) ===')
print('joint | axis | факт° | эталон° | diff°')
for j in joints:
    for ax in ['X','Y','Z']:
        f,r,d,fr,_=B[(j,ax)]
        print(f'{j:14s} {ax} {f:9.2f} {r:9.2f} {d:+8.2f}')
print()
print('=== РАЗЛИЧИЕ A vs B по суставам (факт A − факт B, град) ===')
print('joint | dX | dY | dZ | |d|max')
for j in joints:
    dx=A[(j,'X')][0]-B[(j,'X')][0]; dy=A[(j,'Y')][0]-B[(j,'Y')][0]; dz=A[(j,'Z')][0]-B[(j,'Z')][0]
    print(f'{j:14s} {dx:+8.2f} {dy:+8.2f} {dz:+8.2f} | {max(abs(dx),abs(dy),abs(dz)):6.2f}')
print()
# error stats
import statistics as st
def errs(D):
    return {j: max(abs(D[(j,a)][2]) for a in 'XYZ') for j in joints}
ea=errs(A); eb=errs(B)
print('max |diff| по суставу (град):')
for j in joints:
    print(f'  {j:14s} A={ea[j]:6.2f}  B={eb[j]:6.2f}')
# mean over 11 eps? frames count
print('frames A/B:', A[('Neck','X')][3], B[('Neck','X')][3])
