import re, json, numpy as np, os
# parse Unity YAML anim R_Walking: get rotation curves for paths
a=r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim"
t=open(a,encoding='utf-8',errors='replace').read()
# split curves: occurrences of "  - curve:\n"
parts=t.split('  - curve:')
print('parts',len(parts))
# check a rotation curve block
blk=parts[1]
print(blk[:500])
print('...tail...')
print(blk[-500:])
