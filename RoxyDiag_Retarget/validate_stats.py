exec(open('validate_all.py',encoding='utf-8-sig').read().split("res=[]")[0])
# mapped pairs only
mapped={tn['path'] for _,tn in links}
print('mapped targets',len(mapped))
import math
rows=[]
for p in sorted(mapped):
    if p not in curves or p not in all_src_world[0]: continue
    leaf=p.split('/')[-1]
    errs=[dist(all_src_world[k][p],curves[p][k]) for k in range(len(curves[p]))]
    rows.append((max(errs),float(np.mean(errs)),leaf,p))
non_tail=[r for r in rows if not (r[2].startswith('Tail ') or r[2].startswith('TailF_'))]
tail=[r for r in rows if (r[2].startswith('Tail ') or r[2].startswith('TailF_'))]
print('mapped curves compared',len(rows),'non-tail',len(non_tail),'tail',len(tail))
for label,rs in [('non-tail',non_tail),('tail',tail)]:
    mx=sorted(rs,reverse=True)
    print(label,'max',round(mx[0][0],3),mx[0][2],'median max',round(float(np.median([r[0] for r in mx])),4),'95pct',round(float(np.percentile([r[0] for r in mx],95)),3))
    print(' worst5:',[(round(r[0],3),r[2]) for r in mx[:5]])
    print(' >1deg:',sum(1 for r in mx if r[0]>1),' >0.1deg:',sum(1 for r in mx if r[0]>0.1))
print('non-tail bones:',[r[2] for r in non_tail])
print('tail bones:',[r[2] for r in tail])
# tail ends + extra bones excluded
