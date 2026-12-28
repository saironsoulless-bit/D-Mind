p='eval_long_gif.py'; s=open(p,encoding='utf-8').read()
# allow XML override via env
old="""import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')"""
new="""import roxy_model
_xml = os.environ.get('ROXY_XML', '')
roxy_model.POS_XML = _xml if _xml else os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')"""
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('xml env ok')
