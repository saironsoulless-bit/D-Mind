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
for step in [2500000,3000000,4000000,4500000,5000000]:
    rows=[]
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN21c_%d_*.csv'%step)): rows+=load(p)
    m=lambda k: sum(float(r[k]) for r in rows)/len(rows)
    print(step//1000,'k eps',len(rows),'footPathPerSec %.3f lifsPerSec %.2f meanLift %.3f flips %s rmsCom %.3f'%(m('footPathPerSec'),m('liftsPerSec'),m('footLiftMax'),m('contactFlipsPerSec'),m('rmsComSpeed')))
