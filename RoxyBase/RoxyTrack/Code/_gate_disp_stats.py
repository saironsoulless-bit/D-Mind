import json, os, numpy as np
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
d=json.load(open(os.path.join(BC,'velocity_gate_work_eval.json')))['gatework_bc_thr0.3']
cls=json.load(open(os.path.join(BC,'candidates_v3_classified.json'),encoding='utf-8'))
disp={c['clip_id'] for c in cls['clips'] if c['class_win']=='displacement'}
pcs=[pc for pc in d['walk']['per_clip'] if pc['clip'] in disp]
n=sum(pc['n_ep'] for pc in pcs); ok=sum(pc['walk_ok'] for pc in pcs); gait=sum(pc.get('gait_cycle_all',0) for pc in pcs)
print('GATE thr.3 DISP n=%d clips=%d | walking %.3f | gait %.3f | surv %.2f | mpjpe %.3f | flight %.3f | frozen %d'%(n,len(pcs),ok/n,gait/n,sum(pc['surv_mean']*pc['n_ep'] for pc in pcs)/n,sum(pc['mpjpe']*pc['n_ep'] for pc in pcs)/n,sum(pc['flight']*pc['n_ep'] for pc in pcs)/n,sum(pc['frozen'] for pc in pcs)))
s=d['walk']['summary']; print('walk summary', {k:s[k] for k in ('walking_survival','gait_cycle_frac','surv_mean','surv_std','mpjpe_mean','flight_mean','frozen_episodes','ref_frac_mean')})
