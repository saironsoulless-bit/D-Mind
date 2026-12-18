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
for step in [3000000,5000000,7000000,7500000]:
    rows=[]
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN21c_%d_*.csv'%step)): rows+=load(p)
    m=lambda k: sum(float(r[k]) for r in rows)/len(rows)
    print(step//1000,'k: footPath/s %.3f  lifts/s %.2f  flips/s %.2f  rmsCom %.3f  sway/s %.3f'%(m('footPathPerSec'),m('liftsPerSec'),m('contactFlipsPerSec'),m('rmsComSpeed'),m('swayPerSec')))
