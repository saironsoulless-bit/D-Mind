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
for step in [2500000,3000000]:
    rows=[]
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN22_%d_*.csv'%step)): rows+=load(p)
    A=[r for r in rows if r['refIdx']=='0']; I=[r for r in rows if r['refIdx']!='0']
    med=lambda rr,k: st.median([float(r[k]) for r in rr]) if rr else 0
    print(f'{step//1000}k: ALL med={st.median([float(r["seconds"]) for r in rows]):.2f} | REF_A n={len(A)} med={med(A,"seconds"):.2f} head={med(A,"headErrRad")*57.2958:.2f}deg comPoly={sum(float(r["comPolyPctAll"]) for r in A)/max(1,len(A)):.3f} | IDLE n={len(I)} med={med(I,"seconds"):.2f} head={med(I,"headErrRad")*57.2958:.2f} clipErr={med(I,"clipErrRad")*57.2958:.2f} comPoly={sum(float(r["comPolyPctAll"]) for r in I)/max(1,len(I)):.3f}')
