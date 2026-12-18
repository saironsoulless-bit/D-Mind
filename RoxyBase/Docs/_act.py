import re,glob
for pat in ['DIAG_300k_actions_*.csv','DIAG_bc8init_actions_*.csv']:
    for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat)):
        t=open(p,encoding='utf-8-sig').read()
        tail=[l for l in t.splitlines() if l.startswith('#')]
        print(p.split('\\')[-1], '|', ' '.join(tail))
