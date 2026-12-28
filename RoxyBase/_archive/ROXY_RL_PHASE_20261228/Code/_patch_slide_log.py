p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="""                   phase_corr=float(np.mean([x.get('phase_corr', 0.0) for x in INF])), r_heading=float(np.mean([x.get('r_heading', 0.0) for x in INF])))"""
new="""                   phase_corr=float(np.mean([x.get('phase_corr', 0.0) for x in INF])), r_heading=float(np.mean([x.get('r_heading', 0.0) for x in INF])),
                   slide_v=float(np.mean([x.get('slide_v', 0.0) for x in INF])), r_slide=float(np.mean([x.get('r_slide', 0.0) for x in INF])))"""
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('log slide added')
