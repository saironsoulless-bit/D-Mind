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
def stat(tag,pat):
    rows=[]
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat)): rows+=load(p)
    sec=[float(r['seconds']) for r in rows]
    m=lambda k: sum(float(r[k]) for r in rows)/len(rows)
    print(f"{tag}: eps={len(rows)} median={st.median(sec):.2f} mean={sum(sec)/len(sec):.2f} | rev/s={m('reversalsPerSec'):.2f} | jointDeg/s={m('jointDegPerSec'):.1f} | neckPitchRms={m('neckPitchRmsDeg'):.2f} | headPitchRms={m('headPitchRmsDeg'):.2f} | comPoly={m('comPolyPctAll'):.3f} | footPath/s={m('footPathPerSec'):.3f} | rmsCom={m('rmsComSpeed'):.3f}")
stat('10M СЭМПЛИРОВАНИЕ ','PHASE2_RAN21c_10000000_*.csv')
stat('10M ДЕТЕРМИНИРОВАННО','PHASE2_RAN21c_DET_10000000_*.csv')
