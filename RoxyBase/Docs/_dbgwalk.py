import re
txt=open(r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim',encoding='utf-8').read()
print('section headers:', re.findall(r'^\s*(m_\w+Curves|m_\w+Curve)\s*:', txt, re.M)[:20])
# индентация строк path:
ind=set(len(l)-len(l.lstrip(' ')) for l in txt.splitlines() if l.strip().startswith('path:'))
print('path indentation levels:', ind)
# индентация '- curve:'
ind2=set(len(l)-len(l.lstrip(' ')) for l in txt.splitlines() if l.strip().startswith('- curve:'))
print('- curve: indentation levels:', ind2)
# какие имена встречаются
paths=[l.strip()[6:] for l in txt.splitlines() if l.strip().startswith('path:')]
names=sorted(set(p.split('/')[-1] for p in paths))
print('names count', len(names))
for n in names:
    if 'Arm' in n or 'Shoulder' in n or 'Elbow' in n or 'Hand' in n: print('  ', n)
# сколько раз имя Left Arm встречается
print('Left Arm count:', sum(1 for p in paths if p.endswith('Left Arm')))
print('Hips count:', sum(1 for p in paths if p.endswith('Hips')))
