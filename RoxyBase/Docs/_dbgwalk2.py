import re, io, sys
sys.stdout=io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
txt=open(r'C:\SAIRON\RoxyBase\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim',encoding='utf-8').read()
mrot=re.search(r'm_RotationCurves:\n(.*?)\n  m_CompressedRotationCurves:', txt, re.S)
rot=mrot.group(1)
paths=[l.strip()[6:] for l in rot.splitlines() if l.strip().startswith('path:')]
print('paths in rotation section:', len(paths))
for p in paths: print('  ', p)
# другие секции
for sec in ['m_PositionCurves','m_ScaleCurves','m_EulerCurves','m_FloatCurves']:
    m=re.search(sec+r':\n(.*?)(?=\n  m_\w+:)', txt, re.S)
    if m: print(sec, 'paths:', len([l for l in m.group(1).splitlines() if l.strip().startswith('path:')]))
