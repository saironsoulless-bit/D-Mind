p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("        hard_phase_fail = bool(HARD_PHASE and not match)","        hard_phase_fail = bool(HARD_PHASE and not match and self.steps > 15)   # grace 0.5 c: старт со стойки")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('grace added')
