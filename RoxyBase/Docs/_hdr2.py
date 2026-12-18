import csv, glob
for p in sorted(glob.glob(r'C:\SAIRON\RoxyBase\Docs\DIAG_bc8init_*.csv')):
    with open(p, encoding='utf-8-sig') as f:
        hdr=next(csv.reader(f))
        first=next(csv.reader(f))
    print(p.split('\\')[-1], 'cols', len(hdr), 'row0', first[:3])
    print('   hdr repr start:', repr(hdr[:3]))
