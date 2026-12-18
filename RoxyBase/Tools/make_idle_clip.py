import math, csv, io
# ---- RAN 22: процедурный IDLE-клип 8.0 c, 30 к/с, зацикленный ----
# База — REF_A (локальные углы из Docs/ref_pose.log, рад). Добавки — в градусах.
A = {
 'Hips':[-1.5670,-1.3384,1.3180],'Spine':[-0.0108,3.1416,3.1370],'Chest':[0.0083,-0.0007,-0.0028],
 'Neck':[0.2369,0.0013,0.0018],'Head':[-0.2404,-0.0006,0.0009],
 'Left Shoulder':[-1.3264,-2.2849,-2.4431],'Right Shoulder':[-1.3276,2.2901,2.4375],
 'Left Arm':[-1.2165,-0.1674,0.0055],'Right Arm':[-1.2179,0.1675,-0.0062],
 'Left Elbow':[0.0011,-0.0974,0.0217],'Right Elbow':[0.0009,0.0974,-0.0223],
 'Left Hand':[-0.2639,-0.1320,-0.1216],'Right Hand':[-0.2396,0.1246,0.1349]}
joints=['Hips','Spine','Chest','Neck','Head','Left Shoulder','Right Shoulder','Left Arm','Right Arm','Left Elbow','Right Elbow','Left Hand','Right Hand']
T=8.0; FPS=30; NF=int(T*FPS)+1

def smooth(a,b,x):
    if b<=a: return 0.0
    u=max(0.0,min(1.0,(x-a)/(b-a))); return u*u*(3-2*u)
def pulse(t, t0, t1, t2, t3):
    # 0 до t0, плавно 1 к t1, держим до t2, плавно 0 к t3
    return smooth(t0,t1,t)* (1.0-smooth(t2,t3,t))
def d(t):
    w=2*math.pi
    out={j:[0.0,0.0,0.0] for j in joints}
    # ОПОРА ~70/30: вес на левой ноге -> таз и позвоночник мягко смещаются влево
    s=math.sin(w*t/T)
    out['Hips'][2]+= -4.0*s          # крен таза в сторону опоры (Z)
    out['Hips'][0]+=  1.2*s          # лёгкий кивок таза
    out['Spine'][2]+=  3.0*s
    out['Chest'][2]+=  1.2*math.sin(w*t/T+0.4)
    out['Spine'][1]+=  1.5*s
    # ГОЛОВА МЕДЛЕННО ОСМАТРИВАЕТСЯ
    out['Neck'][1]+=  11.0*math.sin(w*t/4.0)
    out['Head'][1]+=  8.0*math.sin(w*t/4.0+0.5)
    out['Head'][0]+=  2.0*math.sin(w*t/8.0)
    out['Neck'][0]+=  1.2*math.sin(w*t/8.0)
    # ОДНА РУКА (правая) ПЕРИОДИЧЕСКИ ПОДНИМАЕТСЯ К ЛИЦУ (разглядывание ногтей) и опускается
    e=pulse(t, 2.0, 3.0, 5.6, 6.8)
    out['Right Shoulder'][0]+= 22.0*e
    out['Right Shoulder'][1]+= -6.0*e
    out['Right Arm'][0]+= 26.0*e
    out['Right Arm'][1]+=  8.0*e
    out['Right Elbow'][2]+= 55.0*e
    out['Right Elbow'][0]+= 10.0*e
    out['Right Hand'][0]+= 12.0*e
    out['Neck'][0]+=  -3.0*e
    out['Head'][0]+=  -4.0*e
    # левая рука — лёгкое покачивание
    out['Left Arm'][1]+= 2.0*s
    out['Left Elbow'][0]+= 1.0*math.sin(w*t/T+0.8)
    return out

rows=[]
for f in range(NF):
    t=f/FPS
    dd=d(t)
    vals=[]
    for j in joints:
        base=A[j]
        vals.append([base[0]+math.radians(dd[j][0]), base[1]+math.radians(dd[j][1]), base[2]+math.radians(dd[j][2])])
    rows.append(vals)

# --- зеркало: лево<->право, Y и Z инвертируются, X сохраняется; вертикаль (Y) не искажается ---
swap={'Left Shoulder':'Right Shoulder','Right Shoulder':'Left Shoulder','Left Arm':'Right Arm','Right Arm':'Left Arm',
      'Left Elbow':'Right Elbow','Right Elbow':'Left Elbow','Left Hand':'Right Hand','Right Hand':'Left Hand'}
def mirror(rows):
    out=[]
    for fr in rows:
        m=[[0.0,0.0,0.0] for _ in joints]
        for i,j in enumerate(joints):
            src=swap.get(j,j); si=joints.index(src)
            x,y,z=fr[si]
            m[i]=[x,-y,-z]
        out.append(m)
    return out
mir=mirror(rows)

with open(r'C:\SAIRON\RoxyBase\Docs\idle_clip.csv','w',newline='',encoding='utf-8') as f:
    w=csv.writer(f); w.writerow(['frame','t_s']+[f'{j}_{a}' for j in joints for a in 'XYZ'])
    for fi,fr in enumerate(rows): w.writerow([fi,round(fi/FPS,4)]+[f'{v:.6f}' for jj in fr for v in jj])
with open(r'C:\SAIRON\RoxyBase\Docs\idle_clip_mirror.csv','w',newline='',encoding='utf-8') as f:
    w=csv.writer(f); w.writerow(['frame','t_s']+[f'{j}_{a}' for j in joints for a in 'XYZ'])
    for fi,fr in enumerate(mir): w.writerow([fi,round(fi/FPS,4)]+[f'{v:.6f}' for jj in fr for v in jj])

# --- C# файл с запечёнными кадрами (лево-опорный) ---
with open(r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Scripts\RoxyIdleClip.cs','w',encoding='utf-8') as f:
    f.write('// АВТОГЕНЕРАЦИЯ (Tools/make_idle_clip.py): процедурный IDLE-клип RAN 22.\n')
    f.write('// 8.0 c, 30 к/с, %d кадр = 0 (цикл замкнут). Значения — ЛОКАЛЬНЫЕ углы 13 суставов, рад.\n'%NF)
    f.write('// База — REF_A; вес ~70/30 на левую ногу (таз/позвоночник), голова осматривается,\n')
    f.write('// правая рука периодически поднимается к лицу (разглядывание ногтей).\n')
    f.write('// Зеркальная (право-опорная) версия строится в рантайме: L<->R, Y и Z инвертируются, X сохраняется.\n')
    f.write('public static class RoxyIdleClip\n{\n')
    f.write('    public const float LengthSec = 8.0f;\n')
    f.write('    public const float Fps = 30f;\n')
    f.write('    public const int Frames = %d;\n'%NF)
    f.write('    static readonly float[][][] _frames = new float[][][]\n    {\n')
    for fr in rows:
        f.write('        new float[][] { ' + ', '.join('new float[] { %.5ff, %.5ff, %.5ff }'%(a[0],a[1],a[2]) for a in fr) + ' },\n')
    f.write('    };\n')
    f.write('    /// <summary>Кадр клипа (лево-опорный), 13 суставов x 3 оси, рад.</summary>\n')
    f.write('    public static float[][] Frame(int f)\n    {\n        int n = _frames.Length;\n        f = ((f % (n - 1)) + (n - 1)) % (n - 1);\n        return _frames[f];\n    }\n')
    f.write('}\n')
print('frames',NF,'csv ok, cs ok')
# --- проверка замкнутости цикла ---
md=0.0
for j in range(13):
    for a in range(3):
        md=max(md,abs(rows[0][j][a]-rows[-1][j][a]))
print('max |frame0 - frameN| = %.6f rad'%md)
# --- проверка зеркала ---
print('mirror check: X equal=%s, Y negated=%s, Z negated=%s'%(
  all(abs(mir[fi][i][0]-rows[fi][joints.index(swap.get(j,j))][0])<1e-9 for fi in (0,60,120,180,240) for i,j in enumerate(joints)),
  all(abs(mir[fi][i][1]+rows[fi][joints.index(swap.get(j,j))][1])<1e-9 for fi in (0,60,120,180,240) for i,j in enumerate(joints)),
  all(abs(mir[fi][i][2]+rows[fi][joints.index(swap.get(j,j))][2])<1e-9 for fi in (0,60,120,180,240) for i,j in enumerate(joints))))
