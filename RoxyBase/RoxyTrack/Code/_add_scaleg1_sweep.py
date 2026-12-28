p='run_sweep.py'; s=open(p,encoding='utf-8').read()
s=s.replace("SWEEP = {'mass05': 'roxy_track_v3_sweep_mass05.xml', 'force2': 'roxy_track_v3_sweep_force2.xml',\n         'gain10': 'roxy_track_v3_sweep_gain10.xml'}","SWEEP = {'mass05': 'roxy_track_v3_sweep_mass05.xml', 'force2': 'roxy_track_v3_sweep_force2.xml',\n         'gain10': 'roxy_track_v3_sweep_gain10.xml', 'scaleg1': 'roxy_track_v3_scaleg1.xml'}")
open(p,'w',encoding='utf-8').write(s); print('scaleg1 added')
