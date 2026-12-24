p="balance_work.py"; s=open(p,encoding="utf-8").read()
s=s.replace("        if _gstep % 50000 == 0:","        if (it + 1) % 25 == 0:")
open(p,"w",encoding="utf-8").write(s)
import ast; ast.parse(s); print("eval cadence fixed: every 25 iters (~51200 steps)")
