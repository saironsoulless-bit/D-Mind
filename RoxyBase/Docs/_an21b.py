import csv,glob,statistics as st
rows=[]
for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\PHASE2_RAN21_200k_*.csv')):
    with open(p,encoding='utf-8-sig') as f:
        r=csv.reader(f); h=next(r)
        for row in r:
            if not row or not row[0].strip().isdigit(): break
            if row[0]!='0': rows.append(dict(zip(h,row)))
print('eps',len(rows))
for tag in ['0','1']:
    rr=[r for r in rows if r['refIdx']==tag]
    he=[float(r['headErrRad'])*57.2958 for r in rr]
    print('REF_'+tag,'n',len(rr),'head median %.2f deg mean %.2f max %.2f'%(st.median(he),sum(he)/len(he),max(he)))
he=[float(r['headErrRad'])*57.2958 for r in rows]
print('all head median %.2f mean %.2f'%(st.median(he),sum(he)/len(he)))
sec=[float(r['seconds']) for r in rows]
print('median',round(st.median(sec),2),'mean',round(sum(sec)/len(sec),2),'max',round(max(sec),2))
print('comPolyAll mean %.3f 2s mean %.3f'%(sum(float(r['comPolyPctAll']) for r in rows)/len(rows),sum(float(r['comPolyPct2s']) for r in rows)/len(rows)))
print('neckPitchRmsDeg mean %.2f headPitchRmsDeg mean %.2f'%(sum(float(r['neckPitchRmsDeg']) for r in rows)/len(rows),sum(float(r['headPitchRmsDeg']) for r in rows)/len(rows)))
