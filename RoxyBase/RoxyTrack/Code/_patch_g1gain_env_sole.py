p='g1gain_env.py'; s=open(p,encoding='utf-8').read()
s=s.replace("G1GAIN_XML = os.path.join(HERE, 'roxy_track_v3_g1gain.xml')","G1GAIN_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')")
s=s.replace("def use_g1gain():\n    roxy_model.POS_XML = G1GAIN_XML","def use_g1gain():\n    roxy_model.POS_XML = G1GAIN_XML\n\n\ndef use_g1gain_sole():\n    roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')")
open(p,'w',encoding='utf-8').write(s); print('patched g1gain_env')
