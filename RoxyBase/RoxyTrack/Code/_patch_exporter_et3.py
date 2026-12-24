p="export_player_data.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            _ppost, _qpost, _, _ = env.model_state()
            _mp = float(np.linalg.norm(_ppost - rpos, axis=1).mean())''',
'''            _ppost, _qpost, _, _ = env.model_state()
            _rpost = env.ref_state(min(env.frame, env.T - 1))[0]   # ref на НОВОМ кадре (как в eval_ramp)
            _mp = float(np.linalg.norm(_ppost - _rpost, axis=1).mean())''')
open(p,"w",encoding="utf-8").write(s); print("exporter uses post-step ref for mp ET")
