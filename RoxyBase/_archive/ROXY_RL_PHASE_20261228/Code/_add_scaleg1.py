p='make_sweep_xmls.py'; s=open(p,encoding='utf-8').read()
s=s.replace("if __name__ == '__main__':\n    main()","""def make_scaleg1(s):
    \"\"\"Диагностика 2 (приказ 16): масса ×0.3, forcerange ×2, gain 15° (kp ×1/3, kv ×sqrt(1/3)).\"\"\"
    s = scale_mass(s, 0.3)
    s = scale_force(s, 2.0)
    s = scale_gain(s, 1.0 / 3.0)
    return s


if __name__ == '__main__':
    main()
    s0 = open(SRC, encoding='utf-8').read()
    out = make_scaleg1(s0)
    p = os.path.join(HERE, 'roxy_track_v3_scaleg1.xml')
    open(p, 'w', encoding='utf-8').write(out)
    print('wrote', p)""")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('ok')
