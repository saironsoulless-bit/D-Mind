p='g1gain_canon.py'; s=open(p,encoding='utf-8').read()
s=s.replace("    ap.add_argument('--tag', default='g1gain')","    ap.add_argument('--tag', default='g1gain')\n    ap.add_argument('--orig', action='store_true')")
open(p,'w',encoding='utf-8').write(s); print('added --orig')
