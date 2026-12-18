import csv, math, io, sys
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
def load(p):
    d={}
    with open(p,encoding='utf-8-sig') as f:
        for row in csv.DictReader(f):
            d[(row['joint'],row['axis'])]=(float(row['factMeanDeg']),float(row['refDeg']),float(row['diffDeg']))
    return d
def q(e):
    # euler XYZ (deg, Unity order ZXY intrinsic) approximate; use rotmatrix from euler XYZ order
    x,y,z=[math.radians(v) for v in e]
    cx,sx=math.cos(x/2),math.sin(x/2); cy,sy=math.cos(y/2),math.sin(y/2); cz,sz=math.cos(z/2),math.sin(z/2)
    # Unity: ZXY
    return (cy*cz*cx+sy*sz*sx, cy*sz*cx+sy*cz*sx, sy*cz*cx-cy*sz*sx, cy*cz*sx-sy*sz*cx)
def ang(a,b):
    d=abs(sum(i*j for i,j in zip(a,b))); d=min(1.0,d)
    return math.degrees(2*math.acos(d))
A=load(r'C:\SAIRON\RoxyBase\Docs\POSEMEANS_RAN21c_10M_REF0.csv')
B=load(r'C:\SAIRON\RoxyBase\Docs\POSEMEANS_RAN21c_10M_REF1.csv')
joints=[]
for (j,ax) in A:
    if j not in joints: joints.append(j)
def qa(tab,j): return q([tab[(j,'X')][0],tab[(j,'Y')][0],tab[(j,'Z')][0]])
def qr(tab,j): return q([tab[(j,'X')][1],tab[(j,'Y')][1],tab[(j,'Z')][1]])
print('JOINT           F_A_X   R_A_X   dX_A |  F_B_X   R_B_X   dX_B | angA  angB | dX_AB  angAB')
for j in joints:
    fa,ra,da=A[(j,'X')]; fb,rb,db=B[(j,'X')]
    aA=ang(qa(A,j),qr(A,j)); aB=ang(qa(B,j),qr(B,j)); aAB=ang(qa(A,j),qa(B,j))
    print(f'{j:14s} {fa:8.2f} {ra:8.2f} {da:+7.2f} | {fb:8.2f} {rb:8.2f} {db:+7.2f} | {aA:5.2f} {aB:5.2f} | {fa-fb:+6.2f} {aAB:6.2f}')
