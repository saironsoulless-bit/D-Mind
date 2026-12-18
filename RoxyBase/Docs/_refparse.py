import re, json
names=["Hips","Spine","Chest","Neck","Head","Left Shoulder","Right Shoulder","Left Arm","Right Arm","Left Elbow","Right Elbow","Left Hand","Right Hand"]
def parse(path):
    d={}
    for l in open(path,encoding='utf-8'):
        if l.startswith('#') or 'parent=' not in l: continue
        for n in names:
            if l.startswith(n+' '):
                p=l[len(n)+1:].split('|')[0].strip().split()
                d[n]=[float(x) for x in p[:3]]
                break
    return d
a=parse(r'C:\SAIRON\RoxyBase\Docs\ref_pose.log'); b=parse(r'C:\SAIRON\RoxyBase\Docs\ref_pose_B.log')
for n in names:
    print(f'{n:14s} A=({a[n][0]:+.4f},{a[n][1]:+.4f},{a[n][2]:+.4f})  B=({b[n][0]:+.4f},{b[n][1]:+.4f},{b[n][2]:+.4f})')
print('counts', len(a), len(b))
