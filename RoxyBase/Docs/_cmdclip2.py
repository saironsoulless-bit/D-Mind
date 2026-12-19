import csv, statistics as st, io, sys
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
def load(p):
    rows=[]
    with open(p,encoding='utf-8-sig') as f:
        r=csv.reader(f); h=next(r)
        for row in r:
            if not row or not row[0].strip().isdigit(): break
            if row[0]=='0': continue
            rows.append(dict(zip(h,row)))
    return rows
for cmd in (0,1,2):
    rows=load(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN22_3M_cmd%d.csv'%cmd)
    sec=[float(x['seconds']) for x in rows]
    ce=[float(x['clipErrRad'])*57.2958 for x in rows]
    he=[float(x['headErrRad'])*57.2958 for x in rows]
    print(f'cmd{cmd}: n={len(rows)} med={st.median(sec):.2f}s clipErr={st.median(ce):.2f}deg head={st.median(he):.2f}deg')
    print('   clipErr per ep:', [round(v,1) for v in ce])
