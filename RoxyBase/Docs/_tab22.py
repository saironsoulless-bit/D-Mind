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
for step in range(500000,10000001,500000):
    fs=sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN22_%d_*.csv'%step))
    if not fs: continue
    rows=[]
    for p in fs: rows+=load(p)
    sec=[float(r['seconds']) for r in rows]
    A=[r for r in rows if r['refIdx']=='0']; I=[r for r in rows if r['refIdx']!='0']
    he=lambda rr:[float(r['headErrRad'])*57.2958 for r in rr]
    m=lambda k: sum(float(r[k]) for r in rows)/len(rows)
    clipv=[float(r['clipErrRad'])*57.2958 for r in I] if I else [0]
    print(f"{step//1000:5d}k eps={len(rows):3d} med={st.median(sec):5.2f} | A_head={st.median(he(A)) if A else 0:5.2f} (n={len(A)}) | IDLE n={len(I)} clipErr={st.median(clipv):5.2f} | comPoly={m('comPolyPctAll'):.3f} | neckRms={m('neckPitchRmsDeg'):5.2f} | rev/s={m('reversalsPerSec'):5.2f}")
