p='eval_legonly.py'; s=open(p,encoding='utf-8').read()
old="""            gp = env.d.geom_xpos.copy(); sv = 0.0
            if prevg is not None:
                for gi in env._sole:
                    dv = float(np.hypot(gp[gi][0] - prevg[gi][0], gp[gi][2] - prevg[gi][2]) / env.dt_ctrl)
                    if dv > sv: sv = dv
            prevg = gp; sl.append(sv)
            lc, rc = foot_contacts(env)"""
new="""            lc, rc = foot_contacts(env)
            gp = env.d.geom_xpos.copy(); sv = 0.0
            if prevg is not None:
                for gi in env._sole:
                    nm = env.m.geom(gi).name
                    if ('Left' in nm and not lc) or ('Right' in nm and not rc): continue
                    dv = float(np.hypot(gp[gi][0] - prevg[gi][0], gp[gi][2] - prevg[gi][2]) / env.dt_ctrl)
                    if dv > sv: sv = dv
            prevg = gp; sl.append(sv)"""
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('slide gating fixed')
