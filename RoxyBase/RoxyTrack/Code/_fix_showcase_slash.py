p='make_demo_showcase.py'; s=open(p,encoding='utf-8').read()
s=s.replace("    wd['clip'] = 'ХОДЬБА со стойки (3.70 с, .208 м/с, .759 м, 4 шага, lift .041)'","    wd['clip'] = 'ХОДЬБА со стойки (3.70 с, .208 м в с, .759 м, 4 шага, lift .041)'")
s=s.replace("    we['clip'] = 'ХОДЬБА со стойки (3.73 с, 3 шага, .74 м)'","    we['clip'] = 'ХОДЬБА со стойки (3.73 с, 3 шага, .74 м)'")
open(p,'w',encoding='utf-8').write(s); print('fixed slashes')
