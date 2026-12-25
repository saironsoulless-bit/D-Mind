p='cpg_walk.py'; s=open(p,encoding='utf-8').read()
s=s.replace("MEAN_L = 0.349\nMEAN_R = 0.344","MEAN_L = 0.3485\nMEAN_R = 0.3446")
open(p,'w',encoding='utf-8').write(s); print('means set 0.3485/0.3446')
