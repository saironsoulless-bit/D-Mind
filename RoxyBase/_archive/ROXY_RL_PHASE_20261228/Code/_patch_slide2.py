p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="""            vv = []; tt = []; ss = 0; lift = []
            while True:"""
new="""            vv = []; tt = []; ss = 0; lift = []; sl_ep = []
            while True:"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("                pcs.append(info.get('phase_corr', 0.0)); vps.append(info.get('vprog', 0.0)); lks.append(info.get('r_lock', 0.0))","                pcs.append(info.get('phase_corr', 0.0)); vps.append(info.get('vprog', 0.0)); lks.append(info.get('r_lock', 0.0)); sl_ep.append(info.get('slide_v', 0.0))")
# add summary fields after dist_mean line
s=s.replace("                    dist_mean=round(float(np.mean(dist)), 2), frozen_frac=round(float(np.mean(fr)), 2),","                    dist_mean=round(float(np.mean(dist)), 2), frozen_frac=round(float(np.mean(fr)), 2),\n                    slide_mean=round(float(np.mean(sls)) if sls else 0.0, 3), slide_max=round(float(np.max([x for x in sls])) if sls else 0.0, 3),\n                    alt_filt_mean=round(float(np.mean(naf)) if naf else 0.0, 1),")
# json slices includes everything from ev dict automatically; print add slide
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('eval slide fields ok')
