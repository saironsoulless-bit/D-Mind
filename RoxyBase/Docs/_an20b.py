import csv, glob, statistics as st
def load(p):
    rows=[]
    with open(p, encoding='utf-8') as f:
        r=csv.reader(f); hdr=next(r)
        for row in r:
            if not row or not row[0].strip().isdigit(): break
            if row[0]=='0': continue
            rows.append(dict(zip(hdr,row)))
    return rows
rows=load(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN20_200k.csv')
print('200k old csv: ep',len(rows),'median',round(st.median([float(r['seconds']) for r in rows]),2))
# distribution of poly area and flips per episode at 300k
r3=[]
for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN20_300k_*.csv')): r3+=load(p)
print('300k episodes:', len(r3))
for r in r3[:8]:
    print(' ep',r['episode'],'t',r['seconds'],'ref',r['refIdx'],'poly2s',r['comPolyPct2s'],'polyAll',r['comPolyPctAll'],'area',r['polyAreaMean'],'min',r['polyAreaMin'],'empty',r['polyEmptyPct'],'flipsPerSec',r['contactFlipsPerSec'],'head',r['headErrRad'])
