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
for tag, pat in [('200k','PHASE2_RAN20_200k*.csv'),('300k','PHASE2_RAN20_300k_*.csv')]:
    fs=sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat)); rows=[]
    for p in fs: rows+=load(p)
    sec=[float(r['seconds']) for r in rows]
    hr=[r for r in rows if r['refIdx']=='0']; hb=[r for r in rows if r['refIdx']=='1']
    he=lambda rr:[float(r['headErrRad']) for r in rr]
    print(tag,'csv',len(fs),'ep',len(rows),'median',round(st.median(sec),2),'max',round(max(sec),2),
          '| A n',len(hr),'head',round(st.median(he(hr)),3) if hr else '-','| B n',len(hb),'head',round(st.median(he(hb)),3) if hb else '-')
    for col in ['rmsComSpeed','comInSupportPct','comPolyPct2s','comPolyPctAll','polyAreaMean','polyAreaMin','polyEmptyPct','contactFlipsPerSec','reversalsPerSec']:
        if col not in rows[0]: continue
        v=[float(r[col]) for r in rows]
        print('   %-22s mean %.3f  median %.3f' % (col, sum(v)/len(v), st.median(v)))
