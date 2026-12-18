import csv, math, io, sys
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
def q(e):
    x,y,z=[math.radians(v) for v in e]
    cx,sx=math.cos(x/2),math.sin(x/2); cy,sy=math.cos(y/2),math.sin(y/2); cz,sz=math.cos(z/2),math.sin(z/2)
    # Unity Euler(x,y,z) = Z then X then Y (extrinsic): q = qY * qX * qZ
    qz=(0,0,sz,cz); qx=(sx,0,0,cx); qy=(0,sy,0,cy)
    def mul(a,b):
        ax,ay,az,aw=a; bx,by,bz,bw=b
        return (aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz)
    return mul(mul(qy,qx),qz)
def ang(a,b):
    d=abs(sum(i*j for i,j in zip(a,b))); d=min(1.0,d)
    return math.degrees(2*math.acos(d))
def load(p):
    d={}
    with open(p,encoding='utf-8-sig') as f:
        for row in csv.DictReader(f):
            d[(row['joint'],row['axis'])]=(float(row['factMeanDeg']),float(row['refDeg']),float(row['diffDeg']))
    return d
A=load(r'C:\SAIRON\RoxyBase\Docs\POSEMEANS_RAN21c_10M_REF0.csv'); B=load(r'C:\SAIRON\RoxyBase\Docs\POSEMEANS_RAN21c_10M_REF1.csv')
joints=[]
for (j,ax) in A:
    if j not in joints: joints.append(j)
def vec(T,j): return [T[(j,'X')][0],T[(j,'Y')][0],T[(j,'Z')][0]]
def ref(T,j): return [T[(j,'X')][1],T[(j,'Y')][1],T[(j,'Z')][1]]
print('joint | dX_A | dX_B | angA | angB | angAB | dY_A dY_B | dZ_A dZ_B')
for j in joints:
    aA=ang(q(vec(A,j)),q(ref(A,j))); aB=ang(q(vec(B,j)),q(ref(B,j))); aAB=ang(q(vec(A,j)),q(vec(B,j)))
    print(f'{j:13s} {A[(j,"X")][2]:+6.2f} {B[(j,"X")][2]:+6.2f} | {aA:5.2f} {aB:5.2f} | {aAB:5.2f} | {A[(j,"Y")][2]:+6.1f} {B[(j,"Y")][2]:+6.1f} | {A[(j,"Z")][2]:+6.1f} {B[(j,"Z")][2]:+6.1f}')
