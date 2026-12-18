import math, re, io, sys
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
def mat(q):
    x,y,z,w=q
    return [[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
            [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],
            [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]]
def mat_yxz(ax,ay,az):
    cx,sx=math.cos(ax),math.sin(ax); cy,sy=math.cos(ay),math.sin(ay); cz,sz=math.cos(az),math.sin(az)
    RX=[[1,0,0],[0,cx,-sx],[0,sx,cx]]
    RY=[[cy,0,sy],[0,1,0],[-sy,0,cy]]
    RZ=[[cz,-sz,0],[sz,cz,0],[0,0,1]]
    def mm(A,B): return [[sum(A[i][k]*B[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
    return mm(mm(RY,RX),RZ)
q=(0.0,0.0,0.7071068,0.7071068) # placeholder
txt=open(r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim',encoding='utf-8').read()
mrot=re.search(r'm_RotationCurves:\n(.*?)\n  m_CompressedRotationCurves:', txt, re.S)
blocks=re.split(r'\n  - curve:', mrot.group(1))
for b in blocks[1:]:
    if 'path: Armature/Hips' in b:
        v=re.findall(r'value: \{x: ([\-\d.eE]+), y: ([\-\d.eE]+), z: ([\-\d.eE]+), w: ([\-\d.eE]+)\}', b)
        q=tuple(float(x) for x in v[0]); print('Hips q0=',q); break
R=mat(q); print('R=',[[round(c,3) for c in r] for r in R])
# gimbal lock x=-90: search z with y=0
for zdeg in [0,90,180,-90]:
    Rc=mat_yxz(-math.pi/2, 0, math.radians(zdeg))
    d=max(abs(R[i][j]-Rc[i][j]) for i in range(3) for j in range(3))
    print('cand x=-90,y=0,z=%d err %.4f'%(zdeg,d))
