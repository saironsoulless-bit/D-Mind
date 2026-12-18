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
    rows=[]
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat)): rows+=load(p)
    after=[]; lowarea=0; empty_ep=0
    for r in rows:
        T=float(r['seconds']); p2=float(r['comPolyPct2s']); pa=float(r['comPolyPctAll'])
        if T>2.05:
            rem=(pa*T - p2*2.0)/(T-2.0)
            after.append(rem)
        if float(r['polyAreaMin'])<0.004: lowarea+=1
        if float(r['polyEmptyPct'])>0: empty_ep+=1
    print(tag,'after-2s COM-in-poly mean %.3f median %.3f'%(sum(after)/len(after),st.median(after)),
          '| eps with minArea<0.004:',lowarea,'/',len(rows),'| eps empty:',empty_ep)
