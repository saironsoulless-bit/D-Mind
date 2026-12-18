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
rows=[]
for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN21_200k_*.csv')): rows+=load(p)
sec=[float(r['seconds']) for r in rows]
hr=[r for r in rows if r['refIdx']=='0']; hb=[r for r in rows if r['refIdx']=='1']
he=lambda rr:[float(r['headErrRad']) for r in rr]
print(f"200k eps={len(rows)} median={st.median(sec):.2f} mean={sum(sec)/len(sec):.2f} max={max(sec):.2f} | A n={len(hr)} head={st.median(he(hr))*57.2958:.1f}deg | B n={len(hb)} head={st.median(he(hb))*57.2958:.1f}deg")
print('comPolyAll mean', round(sum(float(r['comPolyPctAll']) for r in rows)/len(rows),3), '| 2s', round(sum(float(r['comPolyPct2s']) for r in rows)/len(rows),3))
print('neckPitchRmsDeg mean', round(sum(float(r['neckPitchRmsDeg']) for r in rows)/len(rows),2), 'headPitchRmsDeg', round(sum(float(r['headPitchRmsDeg']) for r in rows)/len(rows),2))
