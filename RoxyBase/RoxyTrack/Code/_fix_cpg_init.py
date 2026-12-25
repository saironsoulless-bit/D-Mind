p='cpg.py'; s=open(p,encoding='utf-8').read()
old="""        self.hcoL = HcoMatsuoka(); self.hcoR = HcoMatsuoka(xe=0.05)"""
new="""        # асимметричный старт: L — flexor, R — extensor (иначе оба затухают в 0)
        self.hcoL = HcoMatsuoka(xf=0.05); self.hcoR = HcoMatsuoka(xe=0.05)"""
assert old in s; s=s.replace(old,new,1)
open(p,'w',encoding='utf-8').write(s); print('fixed L init')
