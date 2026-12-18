import csv,glob,statistics as st
def load(p):
    rows=[]
    with open(p,encoding='utf-8-sig') as f:
        r=csv.reader(f); h=next(r)
        for row in r:
            if not row or not row[0].strip().isdigit(): break
            if row[0]=='0': continue
            rows.append(dict(zip(h,row)))
    return rows
print('step | revPerSec | jointDegPerSec | torsoAmpDeg | headAmpDeg | swayPerSec | rmsComSpeed')
for step in range(200000,2000001,200000):
    rows=[]
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN21b_%d_*.csv'%step)): rows+=load(p)
    m=lambda k: sum(float(r[k]) for r in rows)/len(rows)
    print(f"{step//1000:5d}k | {m('reversalsPerSec'):8.2f} | {m('jointDegPerSec'):10.1f} | {m('torsoAmpDeg'):7.1f} | {m('headAmpDeg'):7.1f} | {m('swayPerSec'):7.3f} | {m('rmsComSpeed'):.3f}")
