import csv,glob,statistics as st,os
def load(p):
    rows=[]
    with open(p,encoding='utf-8-sig') as f:
        r=csv.reader(f); h=next(r)
        for row in r:
            if not row or not row[0].strip().isdigit(): break
            if row[0]=='0': continue
            rows.append(dict(zip(h,row)))
    return rows
for step in [200000,400000,600000,800000,1000000,1200000,1400000,1600000,1800000,2000000]:
    fs=sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN21b_%d_*.csv'%step))
    if not fs: continue
    rows=[]
    for p in fs: rows+=load(p)
    sec=[float(r['seconds']) for r in rows]
    hr=[r for r in rows if r['refIdx']=='0']; hb=[r for r in rows if r['refIdx']=='1']
    med=lambda v: round(st.median(v),3)
    hd=lambda rr:[float(r['headErrRad'])*57.2958 for r in rr]
    print(f"{step//1000:4d}k eps={len(rows):3d} med={st.median(sec):5.2f} mean={sum(sec)/len(sec):5.2f} | A_head={med(hd(hr)) if hr else 0:5.2f} B_head={med(hd(hb)) if hb else 0:5.2f} | comPoly={sum(float(r['comPolyPctAll']) for r in rows)/len(rows):.3f} | neckRms={sum(float(r['neckPitchRmsDeg']) for r in rows)/len(rows):5.2f} headRms={sum(float(r['headPitchRmsDeg']) for r in rows)/len(rows):5.2f} | A={len(hr)} B={len(hb)}")
