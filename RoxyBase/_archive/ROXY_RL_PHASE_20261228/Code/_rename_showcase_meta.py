p='make_demo_showcase.py'; s=open(p,encoding='utf-8').read()
s=s.replace("'note': 'Roxy demo: стоит 12.67 s (distill MVP) + ходит 3.73 s / 3 шага / .74 м (stage2b) + 3.70 s /.208/.759 м / 4 шага / lift .041 (stage2d ck100k) + 3.77 s /.204/.777 м / 4 шага / lift .045 (stage2e ck200k)'","'note': 'Roxy demo: стоит 12.67 s (distill MVP) + ПЕРВЫЕ ШАГИ: stage2b 3.73 s / 3 шага / .74 м; stage2d ck100k 3.70 s / .759 м / lift .041; stage2e ck200k 3.77 s / .777 м / 4 шага / lift .045'")
open(p,'w',encoding='utf-8').write(s); print('showcase meta renamed')
