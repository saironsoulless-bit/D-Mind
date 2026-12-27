p='ppo_torque_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("    env = TorqueEnv()\n    env.n_substeps = args.substeps","    env = TorqueEnv(torque_xml=os.path.join(HERE, 'roxy_track_v3_torque_sole.xml'), gains_xml=os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml'))\n    env.n_substeps = args.substeps")
open(p,'w',encoding='utf-8').write(s); print('ppo_torque_shape patched xml')
