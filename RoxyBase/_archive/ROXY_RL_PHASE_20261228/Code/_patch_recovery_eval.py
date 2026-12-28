p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="""    def eval_policy(n_ep=10):
        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []; vps = []; lks = []; sls = []; naf = []"""
new="""    def eval_policy(n_ep=10):
        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []; vps = []; lks = []; sls = []; naf = []
        tmax = []; rec_n = []; rec_ok = []; rec_pk = []"""
assert old in s; s=s.replace(old,new,1)
old2="""            sls.append(float(np.mean(sl_ep)) if sl_ep else 0.0); naf.append(roll.n_alt_filt)"""
new2="""            sls.append(float(np.mean(sl_ep)) if sl_ep else 0.0); naf.append(roll.n_alt_filt)
            tmax.append(float(np.max(tt)))
            pl = [p for p in roll.push_log if 'recovered' in p]
            rec_n.append(len(pl)); rec_ok.append(sum(1 for p in pl if p['recovered'])); rec_pk.append(float(np.max([p['peak'] for p in pl])) if pl else 0.0)"""
assert old2 in s; s=s.replace(old2,new2,1)
old3="""                    alt_filt_mean=round(float(np.mean(naf)) if naf else 0.0, 1),
                    success="""
new3="""                    alt_filt_mean=round(float(np.mean(naf)) if naf else 0.0, 1),
                    tilt_max=round(float(np.max(tmax)) if tmax else 0.0, 1),
                    recovery_rate=round(float(sum(rec_ok) / max(1, sum(rec_n))), 3),
                    n_pushes=int(sum(rec_n)), push_peak=round(float(np.mean(rec_pk)) if rec_pk else 0.0, 1),
                    success="""
assert old3 in s; s=s.replace(old3,new3,1)
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('eval recovery metrics added')
