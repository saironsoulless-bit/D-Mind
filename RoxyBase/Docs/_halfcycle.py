import csv, io, sys, math
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
def load(p):
    rows=list(csv.DictReader(open(p,encoding='utf-8')))
    return rows
# --- legs: half-cycle symmetry: frame f+15 vs mirror(frame f) ---
rows=load(r'C:\SAIRON\RoxyBase\Docs\walk_clip_legs.csv')
LEGS=['Left leg','Right leg','Left Knee','Right Knee','Left Foot','Right Foot','Left Toe','Right Toe']
swap={'Left leg':'Right leg','Right leg':'Left leg','Left Knee':'Right Knee','Right Knee':'Left Knee',
      'Left Foot':'Right Foot','Right Foot':'Left Foot','Left Toe':'Right Toe','Right Toe':'Left Toe'}
N=30; half=15
def get(r,j,a): return math.radians(float(r[f'{j}_{a}']))  # csv in rad already? check
# csv written in radians (values ~0.7)
print('sample Left leg X row0:', rows[0]['Left leg_X'])
err={j:[] for j in LEGS}
def angwrap(v):
    while v>math.pi: v-=2*math.pi
    while v<-math.pi: v+=2*math.pi
    return v
for f in range(N):
    r0=rows[f]; r1=rows[(f+half)%N]
    for j in LEGS:
        sj=swap[j]
        e=[abs(angwrap(get(r1,j,a) - get(r0,sj,a) * (1 if a=='X' else -1))) for a in 'XYZ']
        err[j].append(math.degrees(max(e)))
print('\nПОЛУЦИКЛ walk (ноги): max|frame(f+15) - mirror(frame f)| по суставам, град:')
for j in LEGS:
    print(f'  {j:11s} mean={sum(err[j])/len(err[j]):6.2f}  max={max(err[j]):6.2f}')
allv=[v for j in LEGS for v in err[j]]
print(f'  ИТОГ ноги: mean={sum(allv)/len(allv):.2f}°, max={max(allv):.2f}° -> {"симметрия полуцикла OK (в пределах ошибки округления/несимметрии шага)" if sum(allv)/len(allv)<8 else "несимметрично"}')
# --- 13 joints ---
rows2=load(r'C:\SAIRON\RoxyBase\Docs\walk_clip.csv')
J=['Hips','Spine','Chest','Neck','Head','Left Shoulder','Right Shoulder','Left Arm','Right Arm','Left Elbow','Right Elbow','Left Hand','Right Hand']
sw2={'Left Shoulder':'Right Shoulder','Right Shoulder':'Left Shoulder','Left Arm':'Right Arm','Right Arm':'Left Arm',
     'Left Elbow':'Right Elbow','Right Elbow':'Left Elbow','Left Hand':'Right Hand','Right Hand':'Left Hand'}
print('\nПОЛУЦИКЛ walk (13 суставов, только парные руки):')
for j in ['Left Shoulder','Left Arm','Left Elbow','Left Hand']:
    sj=sw2[j]; ee=[]
    for f in range(N):
        r0=rows2[f]; r1=rows2[(f+half)%N]
        e=[abs(angwrap(math.radians(float(r1[f'{j}_{a}'])) - math.radians(float(r0[f'{sj}_{a}']))*(1 if a=='X' else -1))) for a in 'XYZ']
        ee.append(math.degrees(max(e)))
    print(f'  {j:14s} mean={sum(ee)/len(ee):6.2f}  max={max(ee):6.2f}')
