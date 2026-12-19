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
for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN22_2500000_*.csv')): rows+=load(p)
A=[r for r in rows if r['refIdx']=='0']; I=[r for r in rows if r['refIdx']!='0']
secA=[float(r['seconds']) for r in A]; secI=[float(r['seconds']) for r in I]
print('2.5M: REF_A n=%d med=%.2f | IDLE n=%d med=%.2f'%(len(A),st.median(secA) if A else 0,len(I),st.median(secI) if I else 0))
print('head A med %.2f deg | head IDLE med %.2f deg'%(st.median([float(r['headErrRad'])*57.2958 for r in A]), st.median([float(r['headErrRad'])*57.2958 for r in I]) if I else 0))
print('clipErr IDLE med %.2f deg'%(st.median([float(r['clipErrRad'])*57.2958 for r in I]) if I else 0))
print('comPoly mean %.3f | rmsCom %.3f'%(sum(float(r['comPolyPctAll']) for r in rows)/len(rows), sum(float(r['rmsComSpeed']) for r in rows)/len(rows)))
