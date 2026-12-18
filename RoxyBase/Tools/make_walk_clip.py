import re, math, csv, io, sys
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')

ANIM = r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim'
JOINTS = ['Hips','Spine','Chest','Neck','Head','Left Shoulder','Right Shoulder',
          'Left Arm','Right Arm','Left Elbow','Right Elbow','Left Hand','Right Hand']

full = open(ANIM, encoding='utf-8').read()
# только секция вращений: position/scale-кривые имеют те же пути и перетирали бы словарь
mrot = re.search(r'm_RotationCurves:\n(.*?)\n  m_CompressedRotationCurves:', full, re.S)
txt = mrot.group(1) if mrot else full
print('rotation section bytes:', len(txt))

blocks = re.split(r'\n  - curve:', txt)
curves = {}
for b in blocks[1:]:
    m = re.search(r'\n    path: (.*)$', b, re.M)
    if not m:
        continue
    path = m.group(1).strip()
    t = re.findall(r'time: ([\-\d.eE]+)', b)
    v = re.findall(r'value: \{x: ([\-\d.eE]+), y: ([\-\d.eE]+), z: ([\-\d.eE]+), w: ([\-\d.eE]+)\}', b)
    if not t or not v:
        continue
    curves[path] = [(float(ti), tuple(float(x) for x in q)) for ti, q in zip(t, v)]
print('rotation curves parsed:', len(curves))

def joint_of(path):
    name = path.split('/')[-1]
    return name if name in JOINTS else None

jpath = {}
for p in curves:
    j = joint_of(p)
    if j and j not in jpath:
        jpath[j] = p
print('сопоставлено:', len(jpath), 'из', len(JOINTS))
missing = [j for j in JOINTS if j not in jpath]
if missing:
    print('НЕ найдены:', missing)

def q2euler_zxy(q):
    """Unity Euler из кватерниона: R = RY*RX*RZ (порядок приложения Z, X, Y)."""
    x, y, z, w = q
    R01 = 2*(x*y - z*w)
    R00 = 1 - 2*(y*y + z*z)
    R02 = 2*(x*z + y*w)
    R12 = 2*(y*z - x*w)
    R22 = 1 - 2*(x*x + y*y)
    R10 = 2*(x*y + z*w)
    R11 = 1 - 2*(x*x + z*z)
    sx = max(-1.0, min(1.0, -R12))
    ax = math.asin(sx)
    if R12 > 1.0 - 1e-6 or R12 < -(1.0 - 1e-6):
        # gimbal lock (x = ±90°, так у Hips: корень смотрит вниз): канонизируем —
        # y=0, z = atan2(-R01, R00); та же матрица, но без скачков ±180° на кадре 0
        ay = 0.0
        az = math.atan2(-R01, R00)
    else:
        ay = math.atan2(R02, R22)
        az = math.atan2(R10, R11)
    return ax, ay, az

def sample(path, t):
    ks = curves[path]
    if t <= ks[0][0]:
        return ks[0][1]
    if t >= ks[-1][0]:
        return ks[-1][1]
    for i in range(1, len(ks)):
        if ks[i][0] >= t:
            t0, q0 = ks[i-1]
            t1, q1 = ks[i]
            u = 0.0 if t1 == t0 else (t - t0) / (t1 - t0)
            q = tuple(q0[j]*(1-u) + q1[j]*u for j in range(4))
            n = math.sqrt(sum(c*c for c in q)) or 1.0
            return tuple(c/n for c in q)
    return ks[-1][1]

fps = 30.0
stop = float(re.search(r'm_StopTime: ([\d.]+)', full).group(1))
NF = int(round(stop * fps))
print('длительность %.3f с, кадров в цикле %d' % (stop, NF))

rows = []
for f in range(NF + 1):
    t = f / fps
    fr = []
    for j in JOINTS:
        fr.append(list(q2euler_zxy(sample(jpath[j], t))) if j in jpath else [0.0, 0.0, 0.0])
    rows.append(fr)

# UNWRAP: убираем скачки ±2pi у Эйлеровых осей (иначе амплитуда 180/360 град)
for j in range(13):
    for a in range(3):
        prev = rows[0][j][a]
        for f in range(1, len(rows)):
            v = rows[f][j][a]
            while v - prev > math.pi:
                v -= 2*math.pi
            while v - prev < -math.pi:
                v += 2*math.pi
            rows[f][j][a] = v
            prev = v

d0 = max(abs(rows[0][j][a] - rows[-1][j][a]) for j in range(13) for a in range(3))
print('|frame0 - frameN| до замыкания: %.6f рад' % d0)
rows[-1] = [list(x) for x in rows[0]]
print('после замыкания: %.6f рад' % max(abs(rows[0][j][a]-rows[-1][j][a]) for j in range(13) for a in range(3)))

def write_csv(path, data):
    with open(path, 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f)
        w.writerow(['frame', 't_s'] + ['%s_%s' % (j, a) for j in JOINTS for a in 'XYZ'])
        for fi, fr in enumerate(data):
            w.writerow([fi, round(fi/fps, 4)] + ['%.6f' % v for jj in fr for v in jj])
    print('written', path)

write_csv(r'C:\SAIRON\RoxyBase\Docs\walk_clip.csv', rows)

swap = {'Left Shoulder': 'Right Shoulder', 'Right Shoulder': 'Left Shoulder',
        'Left Arm': 'Right Arm', 'Right Arm': 'Left Arm',
        'Left Elbow': 'Right Elbow', 'Right Elbow': 'Left Elbow',
        'Left Hand': 'Right Hand', 'Right Hand': 'Left Hand'}
mir = []
for fr in rows:
    m = [[0.0, 0.0, 0.0] for _ in JOINTS]
    for i, j in enumerate(JOINTS):
        src = swap.get(j, j)
        si = JOINTS.index(src)
        x, y, z = fr[si]
        m[i] = [x, -y, -z]
    mir.append(m)
write_csv(r'C:\SAIRON\RoxyBase\Docs\walk_clip_mirror.csv', mir)

cs = r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Scripts\RoxyWalkClip.cs'
with open(cs, 'w', encoding='utf-8') as f:
    f.write('// АВТОГЕНЕРАЦИЯ (Tools/make_walk_clip.py): walk-референс из запечённого R_Walking.anim\n')
    f.write('// (пайплайн RuntimeBaker -> .anim -> локальные углы). %.2f c, %d к/с, %d кадров,\n' % (stop, fps, NF+1))
    f.write('// последний кадр = первый (цикл замкнут). ЛОКАЛЬНЫЕ углы 13 суставов, рад.\n')
    f.write('// Зеркальная версия строится рантаймом: L<->R, Y и Z инвертируются, X сохраняется.\n')
    f.write('public static class RoxyWalkClip\n{\n')
    f.write('    public const float LengthSec = %.3ff;\n' % stop)
    f.write('    public const float Fps = %.0ff;\n' % fps)
    f.write('    public const int Frames = %d;\n' % (NF + 1))
    f.write('    static readonly float[][][] _frames = new float[][][]\n    {\n')
    for fr in rows:
        f.write('        new float[][] { ' + ', '.join(
            'new float[] { %.5ff, %.5ff, %.5ff }' % (a[0], a[1], a[2]) for a in fr) + ' },\n')
    f.write('    };\n')
    f.write('    public static float[][] Frame(int f)\n    {\n')
    f.write('        int n = _frames.Length;\n')
    f.write('        f = ((f % (n - 1)) + (n - 1)) % (n - 1);\n')
    f.write('        return _frames[f];\n    }\n}\n')
print('written', cs)

print('\nамплитуды (град) по суставам:')
for j in range(13):
    amps = [max(rows[f][j][a] for f in range(len(rows))) - min(rows[f][j][a] for f in range(len(rows)))
            for a in range(3)]
    print('  %-14s X=%6.1f Y=%6.1f Z=%6.1f' % (JOINTS[j], *[math.degrees(a) for a in amps]))

# зеркальная проверка (численно)
mx = my = mz = 0.0
for fi in range(len(rows)):
    for i, j in enumerate(JOINTS):
        si = JOINTS.index(swap.get(j, j))
        mx = max(mx, abs(mir[fi][i][0] - rows[fi][si][0]))
        my = max(my, abs(mir[fi][i][1] + rows[fi][si][1]))
        mz = max(mz, abs(mir[fi][i][2] + rows[fi][si][2]))
print('\nзеркало: X max|d|=%.6f, Y max|mir+src|=%.6f, Z max|mir+src|=%.6f' % (mx, my, mz))
