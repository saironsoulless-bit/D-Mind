import csv, math, io, sys
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
rows=list(csv.DictReader(open(r'C:\SAIRON\RoxyBase\Docs\walk_clip.csv',encoding='utf-8')))
for f in range(0,31,3):
    r=rows[f]
    print(f, 'HipsX=%.4f Y=%.4f Z=%.4f'%(float(r['Hips_X']),float(r['Hips_Y']),float(r['Hips_Z'])), '  SpineX=%.4f'%float(r['Spine_X']))
print('frame0 vs last:')
r0=rows[0]; r1=rows[-1]
for k in ['Hips_X','Hips_Y','Hips_Z']: print(k, r0[k], r1[k])
