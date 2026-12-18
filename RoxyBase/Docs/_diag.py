import csv, glob, statistics as st
def load(p):
    rows=[]
    with open(p, encoding='utf-8-sig') as f:
        r=csv.reader(f); hdr=next(r)
        if 'seconds' not in hdr: return []
        for row in r:
            if not row or not row[0].strip().isdigit(): break
            if row[0]=='0': continue
            rows.append(dict(zip(hdr,row)))
    return rows
for tag, pat in [('a) zero','DIAG_zero_*.csv'),('b) bc8_init','DIAG_bc8init_*.csv'),('c) 300k','DIAG_300k_v2_*.csv')]:
    fs=[p for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat)) if 'actions' not in p]; rows=[]
    for p in fs: rows+=load(p)
    sec=[float(r['seconds']) for r in rows]
    c2=[float(r['comPolyPct2s']) for r in rows]; ca=[float(r['comPolyPctAll']) for r in rows]
    hr=[float(r['headErrRad']) for r in rows]
    print(f"{tag:12s} runs={len(fs)} eps={len(rows)} median={st.median(sec):.2f} mean={sum(sec)/len(sec):.2f} max={max(sec):.2f} | comPoly2s={sum(c2)/len(c2):.3f} comPolyAll={sum(ca)/len(ca):.3f} | rmsCom={sum(float(r['rmsComSpeed']) for r in rows)/len(rows):.3f} | headErrMed={st.median(hr):.3f}")
    print('    per-run medians:', [round(st.median([float(r['seconds']) for r in load(p)]),2) for p in fs])
