import csv, statistics as st, io, sys
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
for cmd in (0,1,2):
    rows=[]
    with open(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN22_3M_cmd%d.csv'%cmd,encoding='utf-8-sig') as f:
        r=csv.DictReader(f)
        for x in r:
            if x['episode']=='0': continue
            rows.append(x)
    sec=[float(x['seconds']) for x in rows]
    ce=[float(x['clipErrRad'])*57.2958 for x in rows]
    he=[float(x['headErrRad'])*57.2958 for x in rows]
    print(f'cmd{cmd}: n={len(rows)} med={st.median(sec):.2f} clipErr={st.median(ce):.2f} head={st.median(he):.2f} | clipErr per ep:', [round(v,1) for v in ce])
