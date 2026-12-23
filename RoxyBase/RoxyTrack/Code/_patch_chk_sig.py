p=r"test_reward_dm.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''def chk(n,c_): 
    global ok
    if c_: ok+=1
    else: fail.append(n)''','''def chk(n,c_,extra=None):
    global ok
    if c_: ok+=1
    else: fail.append((n,extra))''')
if 'def chk(n,c_,extra=None)' not in s:
    s=s.replace('''def chk(n,c_):
    global ok
    if c_: ok+=1
    else: fail.append(n)''','''def chk(n,c_,extra=None):
    global ok
    if c_: ok+=1
    else: fail.append((n,extra))''')
open(p,"w",encoding="utf-8").write(s); print("chk signature fixed")
