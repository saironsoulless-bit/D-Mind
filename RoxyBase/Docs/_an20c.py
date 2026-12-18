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
for tag, pat in [('100k','PHASE2_RAN20_100kv2_*.csv'),('200k','PHASE2_RAN20_200kv2_*.csv'),('300k','PHASE2_RAN20_300k_*.csv')]:
    fs=sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat)); rows=[]
    for p in fs: rows+=load(p)
    sec=[float(r['seconds']) for r in rows]
    hr=[r for r in rows if r['refIdx']=='0']; hb=[r for r in rows if r['refIdx']=='1']
    he=lambda rr:[float(r['headErrRad']) for r in rr]
    print(f"{tag}: runs={len(fs)} eps={len(rows)} median={st.median(sec):.2f} mean={sum(sec)/len(sec):.2f} max={max(sec):.2f} "
          f"| A n={len(hr)} head={st.median(he(hr)):.3f} [{st.median(he(hr))*57.2958:.1f}deg]"
          f" | B n={len(hb)} head={st.median(he(hb)):.3f} [{st.median(he(hb))*57.2958:.1f}deg]")
    for col in ['rmsComSpeed','comInSupportPct','comPolyPct2s','comPolyPctAll','polyAreaMean','polyAreaMin','polyEmptyPct','contactFlipsPerSec']:
        v=[float(r[col]) for r in rows]
        print(f"   {col:20s} mean={sum(v)/len(v):.3f} median={st.median(v):.3f} min={min(v):.3f} max={max(v):.3f}")
