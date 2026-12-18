import csv,glob
rows=[]
for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\DIAG_300k_actions_*.csv')):
    with open(p,encoding='utf-8-sig') as f:
        r=csv.reader(f); h=next(r)
        rows += [dict(zip(h,x)) for x in r if x and x[0].isdigit()]
for i in range(20):
    rr=[x for x in rows if int(x['idx'])==i]
    if not rr: continue
    n=sum(int(x['steps']) for x in rr)
    ma=sum(float(x['meanAbs'])*int(x['steps']) for x in rr)/n
    dd=sum(float(x['deadPct'])*int(x['steps']) for x in rr)/n
    ss=sum(float(x['satPct'])*int(x['steps']) for x in rr)/n
    print(f"{i:2d} {rr[0]['joint']:14s} {rr[0]['axis']:10s} |a|={ma:.3f} dead={dd*100:.0f}% sat={ss*100:.0f}%")
