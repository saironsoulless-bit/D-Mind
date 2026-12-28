p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="""        elif COM_MODE == 'pen':
            # симметрично: margin/scale, clip ±1 → сильный градиент и при отрицательном margin (exp при -.09 мёртв)
            r_com = float(np.clip(cmargin / COM_SCALE, -1.0, 1.0))"""
new="""        elif COM_MODE == 'pen':
            # симметрично: margin/scale, clip ±1 → сильный градиент и при отрицательном margin (exp при -.09 мёртв)
            r_com = float(np.clip(cmargin / COM_SCALE, -1.0, 1.0))
        elif COM_MODE == 'onesided':
            # ONE-SIDED PENALTY (приказ 11): только штраф за отрицательный margin, НИКАКОЙ награды за положительный
            r_com = -max(0.0, -cmargin) / COM_SCALE        # = −max(0,−margin)/0.0925 ∈ [−1, 0]; при margin>0 → 0"""
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('onesided mode added')
