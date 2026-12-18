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
    fs=sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN21c_%d_*.csv'%step))
    if not fs: continue
    rows=[]
    for p in fs: rows+=load(p)
    sec=[float(r['seconds']) for r in rows]
    hr=[r for r in rows if r['refIdx']=='0']; hb=[r for r in rows if r['refIdx']=='1']
    hd=lambda rr:[float(r['headErrRad'])*57.2958 for r in rr]
    m=lambda k: sum(float(r[k]) for r in rows)/len(rows)
    print(f"{step//1000:5d}k eps={len(rows):3d} med={st.median(sec):5.2f} mean={sum(sec)/len(sec):5.2f} max={max(sec):5.2f} | A_head={st.median(hd(hr)) if hr else 0:5.2f} B_head={st.median(hd(hb)) if hb else 0:5.2f} | comPoly={m('comPolyPctAll'):.3f} | neckRms={m('neckPitchRmsDeg'):5.2f} headRms={m('headPitchRmsDeg'):5.2f} | rev/s={m('reversalsPerSec'):5.2f} | A={len(hr)} B={len(hb)}")
