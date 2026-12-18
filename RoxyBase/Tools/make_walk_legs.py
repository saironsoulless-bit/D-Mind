import re, math, csv, io, sys
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')

ANIM = r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim'
LEGS = ['Left leg', 'Right leg', 'Left Knee', 'Right Knee', 'Left Foot', 'Right Foot', 'Left Toe', 'Right Toe']

full = open(ANIM, encoding='utf-8').read()
mrot = re.search(r'm_RotationCurves:\n(.*?)\n  m_CompressedRotationCurves:', full, re.S)
txt = mrot.group(1)
blocks = re.split(r'\n  - curve:', txt)
curves = {}
for b in blocks[1:]:
    m = re.search(r'\n    path: (.*)$', b, re.M)
    if not m:
        continue
    path = m.group(1).strip()
    t = re.findall(r'time: ([\-\d.eE]+)', b)
    v = re.findall(r'value: \{x: ([\-\d.eE]+), y: ([\-\d.eE]+), z: ([\-\d.eE]+), w: ([\-\d.eE]+)\}', b)
    if t and v:
        curves[path] = [(float(ti), tuple(float(x) for x in q)) for ti, q in zip(t, v)]
print('curves', len(curves))

def q2euler_zxy(q):
    x, y, z, w = q
    R00 = 1 - 2*(y*y + z*z); R01 = 2*(x*y - z*w); R02 = 2*(x*z + y*w)
    R12 = 2*(y*z - x*w);     R10 = 2*(x*y + z*w);  R11 = 1 - 2*(x*x + z*z)
    R22 = 1 - 2*(x*x + y*y)
    ax = math.asin(max(-1.0, min(1.0, -R12)))
    if abs(abs(-R12) - 1.0) < 1e-6:
        ay = 0.0; az = math.atan2(-R01, R00)
    else:
        ay = math.atan2(R02, R22); az = math.atan2(R10, R11)
    return ax, ay, az

def sample(path, t):
    ks = curves[path]
    if t <= ks[0][0]: return ks[0][1]
    if t >= ks[-1][0]: return ks[-1][1]
    for i in range(1, len(ks)):
        if ks[i][0] >= t:
            t0, q0 = ks[i-1]; t1, q1 = ks[i]
            u = 0.0 if t1 == t0 else (t - t0)/(t1 - t0)
            q = tuple(q0[j]*(1-u) + q1[j]*u for j in range(4))
            n = math.sqrt(sum(c*c for c in q)) or 1.0
            return tuple(c/n for c in q)
    return ks[-1][1]

fps = 30.0
stop = float(re.search(r'm_StopTime: ([\d.]+)', full).group(1))
NF = int(round(stop*fps))
legpath = {}
for pth in curves:
    nm = pth.split('/')[-1]
    if nm in LEGS and nm not in legpath:
        legpath[nm] = pth
print('legs matched:', len(legpath), 'of', len(LEGS), 'missing:', [j for j in LEGS if j not in legpath])

rows = []
for f in range(NF+1):
    t = f/fps
    rows.append([list(q2euler_zxy(sample(legpath[j], t))) if j in legpath else [0.0, 0.0, 0.0] for j in LEGS])

for j in range(len(LEGS)):
    for a in range(3):
        prev = rows[0][j][a]
        for f in range(1, len(rows)):
            v = rows[f][j][a]
            while v - prev > math.pi: v -= 2*math.pi
            while v - prev < -math.pi: v += 2*math.pi
            rows[f][j][a] = v; prev = v

d0 = max(abs(rows[0][j][a] - rows[-1][j][a]) for j in range(len(LEGS)) for a in range(3))
print('|f0-fN| before close: %.6f' % d0)
rows[-1] = [list(x) for x in rows[0]]

swapL = {'Left leg': 'Right leg', 'Right leg': 'Left leg', 'Left Knee': 'Right Knee', 'Right Knee': 'Left Knee',
         'Left Foot': 'Right Foot', 'Right Foot': 'Left Foot', 'Left Toe': 'Right Toe', 'Right Toe': 'Left Toe'}
mir = []
for fr in rows:
    m = [[0.0, 0.0, 0.0] for _ in LEGS]
    for i, j in enumerate(LEGS):
        si = LEGS.index(swapL.get(j, j))
        x, y, z = fr[si]; m[i] = [x, -y, -z]
    mir.append(m)

def write(path, data, joints):
    with open(path, 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f)
        w.writerow(['frame', 't_s'] + ['%s_%s' % (j, a) for j in joints for a in 'XYZ'])
        for fi, fr in enumerate(data):
            w.writerow([fi, round(fi/fps, 4)] + ['%.6f' % v for jj in fr for v in jj])
    print('written', path)

write(r'C:\SAIRON\RoxyBase\Docs\walk_clip_legs.csv', rows, LEGS)
write(r'C:\SAIRON\RoxyBase\Docs\walk_clip_legs_mirror.csv', mir, LEGS)

cs = r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Scripts\RoxyWalkLegsClip.cs'
with open(cs, 'w', encoding='utf-8') as f:
    f.write('// АВТОГЕНЕРАЦИЯ (Tools/make_walk_legs.py): НОГИ walk-референса из R_Walking.anim\n')
    f.write('// (RuntimeBaker -> .anim -> локальные углы). %.2f c, %d к/с, %d кадров, цикл замкнут.\n' % (stop, fps, NF+1))
    f.write('// ЛОКАЛЬНЫЕ углы 8 суставов ног, рад. Зеркало: L<->R, Y/Z инвертируются, X сохраняется.\n')
    f.write('public static class RoxyWalkLegsClip\n{\n')
    f.write('    public const float LengthSec = %.3ff;\n    public const float Fps = %.0ff;\n    public const int Frames = %d;\n' % (stop, fps, NF+1))
    f.write('    public static readonly string[] Joints = { ' + ', '.join('"%s"' % j for j in LEGS) + ' };\n')
    f.write('    static readonly float[][][] _frames = new float[][][]\n    {\n')
    for fr in rows:
        f.write('        new float[][] { ' + ', '.join('new float[] { %.5ff, %.5ff, %.5ff }' % (a[0], a[1], a[2]) for a in fr) + ' },\n')
    f.write('    };\n')
    f.write('    public static float[][] Frame(int f)\n    {\n        int n = _frames.Length;\n')
    f.write('        f = ((f % (n - 1)) + (n - 1)) % (n - 1);\n        return _frames[f];\n    }\n}\n')
    # mirror helper: L<->R, Y/Z инвертируются, X сохраняется (вертикаль не искажается)
    f.write('')
print('written', cs)

print('\nамплитуды ног (град):')
for j in range(len(LEGS)):
    amps = [max(rows[f][j][a] for f in range(len(rows))) - min(rows[f][j][a] for f in range(len(rows))) for a in range(3)]
    print('  %-10s X=%6.1f Y=%6.1f Z=%6.1f' % (LEGS[j], *[math.degrees(a) for a in amps]))

mx = my = mz = 0.0
for fi in range(len(rows)):
    for i, j in enumerate(LEGS):
        si = LEGS.index(swapL.get(j, j))
        mx = max(mx, abs(mir[fi][i][0] - rows[fi][si][0]))
        my = max(my, abs(mir[fi][i][1] + rows[fi][si][1]))
        mz = max(mz, abs(mir[fi][i][2] + rows[fi][si][2]))
print('mirror: X max|d|=%.6f Y max|mir+src|=%.6f Z max|mir+src|=%.6f' % (mx, my, mz))
