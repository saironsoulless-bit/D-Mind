import json, numpy as np
d=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\diag_fall_stage2e.json'))
m=np.array([r['margin'] for r in d]); lat=np.array([r['lat'] for r in d]); fwd=np.array([r['fwd'] for r in d])
print('margin: mean %.3f median %.3f min %.3f max %.3f | frac<0 %.2f | frac<-.05 %.2f'%(m.mean(),np.median(m),m.min(),m.max(),(m<0).mean(),(m<-.05).mean()))
print('lat mean %.3f | fwd mean %.3f min %.3f'%(lat.mean(),fwd.mean(),fwd.min()))
print('exp(-((m-.02)/.03)^2) mean %.3f'%np.mean(np.exp(-((m-0.02)/0.03)**2)))
print('clipped -max(0,-m) mean %.3f'%np.mean(-np.maximum(0,-m)))
print('by time: t<2 mean %.3f, 2-3 mean %.3f, 3+ mean %.3f'%(m[:60].mean(), m[60:90].mean(), m[90:].mean()))
