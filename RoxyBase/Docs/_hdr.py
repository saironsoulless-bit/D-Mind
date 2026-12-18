import csv, glob
for pat in ['DIAG_zero_*.csv','DIAG_bc8init_*.csv','DIAG_300k_v2_*.csv']:
    p=sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\\'+pat))[0]
    with open(p, encoding='utf-8-sig') as f:
        hdr=next(csv.reader(f))
    print(pat, '->', p.split('\\')[-1], 'cols', len(hdr), 'has seconds', 'seconds' in hdr, 'first col repr', repr(hdr[0]))
