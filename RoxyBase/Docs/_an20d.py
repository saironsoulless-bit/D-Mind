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
    fs=sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat))
    meds=[]; allsec=[]
    for p in fs:
        rr=load(p); s=[float(r['seconds']) for r in rr]; allsec+=s; meds.append(round(st.median(s),2))
    print(tag,'per-run medians:',meds,'overall median',round(st.median(allsec),2),'n',len(allsec))
    # fraction of episodes >= 5s and >=10s
    print('   >=5s:',sum(1 for x in allsec if x>=5),'/',len(allsec),' >=10s:',sum(1 for x in allsec if x>=10))
# 340k raw training log check
import re
txt=open(r'C:\SAIRON\RoxyBase\Docs\ran20.out',encoding='utf-8',errors='ignore').read()
for m in re.finditer(r'Step: (\d+)\..*?Mean Reward: ([\d.]+)', txt):
    print('log step',m.group(1),'mean reward',m.group(2))
