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
for tag,pat in [('300k','DIAG_300k_v2_*.csv'),('bc8','DIAG_bc8init_*.csv')]:
    rows=[]
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat)): rows+=load(p)
    print(tag,'ep',len(rows),'median',round(st.median([float(r['seconds']) for r in rows]),2),'mean',round(sum(float(r['seconds']) for r in rows)/len(rows),2),'max',round(max(float(r['seconds']) for r in rows),2),
          '| comPoly2s',round(sum(float(r['comPolyPct2s']) for r in rows)/len(rows),3),'| comPolyAll',round(sum(float(r['comPolyPctAll']) for r in rows)/len(rows),3))
    # pool action stats
    acc={}
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat.replace('.csv','_actions_*.csv'))):
        for r in load(p):
            pass
