p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v2.py"
s=open(p,encoding="utf-8").read()
i=s.index('"CMU_MoCap"'); j=s.index('"SOMA_uniform"', i)
seg=s[i:j]
seg2=seg.replace('"Left Toe": "LeftToe"','"Left Toe": "LeftToeBase"').replace('"Right Toe": "RightToe"','"Right Toe": "RightToeBase"')
print("changed:",seg!=seg2)
s=s[:i]+seg2+s[j:]
open(p,"w",encoding="utf-8").write(s)
