import re
for nm in ['W_Glamrock_Roxy_PounceAntic','W_Roxy_Idle_LOOP']:
    p=fr"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\{nm}.anim"
    t=open(p,encoding='utf-8',errors='replace').read()
    paths=re.findall(r'^    path: ([^\n]+)', t, re.M)
    print(nm,'curves',len(paths),'unique',len(set(paths)), 'first paths', paths[:3], 'last', paths[-3:])
    print(' keys per curve sample:', t.count('        time: ')//len(paths))
    # first value of first curve
    print(' first values:', re.findall(r'value: \{x: ([^}]+)\}', t)[:2])
    print(' has localRotation curves? sample attributes in text:', set(re.findall(r'attribute: ([^\n]+)', t)) if 'attribute:' in t else 'none (m_EditorCurves style)')
