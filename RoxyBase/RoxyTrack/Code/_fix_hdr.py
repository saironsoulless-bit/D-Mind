p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="w_prog %.2f w_lock %.2f' % ("
new="w_prog %.2f w_lock %.2f | soft_term %s push %s w_rec %.2f tilt_pen %.0f' % ("
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('ok')
