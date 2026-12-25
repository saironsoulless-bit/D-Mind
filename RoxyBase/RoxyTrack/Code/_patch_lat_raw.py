p='ppo_walkonly.py'; s=open(p,encoding='utf-8').read()
old="""            _lat_pen = max(0.0, -float(_lat_m)) / MARGIN0      # нормировано на запас рабочей стойки 0.0925 м
            _lat_t = -self.w_lat * _lat_pen"""
new="""            # буквальная формула приказа: -w * max(0, edge - CoM) в метрах
            _lat_pen = max(0.0, -float(_lat_m))
            _lat_t = -self.w_lat * _lat_pen"""
assert old in s; s=s.replace(old,new,1)
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('lateral penalty literal (meters)')
