p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="""        elif COM_MODE == 'linear':
            r_com = float(np.clip(cmargin / COM_SCALE, 0.0, 1.0))
        else:"""
new="""        elif COM_MODE == 'linear':
            r_com = float(np.clip(cmargin / COM_SCALE, 0.0, 1.0))
        elif COM_MODE == 'pen':
            # симметрично: margin/scale, clip ±1 → сильный градиент и при отрицательном margin (exp при -.09 мёртв)
            r_com = float(np.clip(cmargin / COM_SCALE, -1.0, 1.0))
        else:"""
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('pen mode added')
