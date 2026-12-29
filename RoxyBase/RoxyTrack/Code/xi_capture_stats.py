"""xi_capture_stats.py — сводка diag_xi_capture.json (+ референс landing error).

Чистит приземления первых 2 кадров (артефакт ресета: контакт появляется сразу после reset),
даёт mean|err|, |fwd|, |lat|, доля ξ в стопе приземления, доля кадров ξ в опоре,
среднюю ξ-margin по кадрам, и для референса ту же landing error (пересчёт, ref уже есть в json
как n_landings_xi_in_foot, но err не считалась — берём только доли).
"""
import json, os
import numpy as np

BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
D = json.load(open(os.path.join(BC, 'diag_xi_capture.json')))

out = {}
for name, v in D.items():
    eps = v['episodes']; s = v['summary']
    L = [l for e in eps for l in e.get('landings', []) if l['k'] > 2]
    row = dict(name=name, n_ep=len(eps), surv_mean=s['surv_mean'],
               frac_xi_in=s['frac_xi_in'], mean_m_xi=s['mean_m_xi'],
               frac_com_in=s['frac_com_in'], mean_m_com=s['mean_m_com'])
    if L:
        err = np.array([l['err'] for l in L]); fwd = np.array([l['err_fwd'] for l in L])
        lat = np.array([l['err_lat'] for l in L])
        row.update(n_landings_clean=len(L), land_per_ep=round(len(L) / len(eps), 2),
                   err_mean=round(float(err.mean()), 3), err_median=round(float(np.median(err)), 3),
                   abs_fwd=round(float(np.abs(fwd).mean()), 3), abs_lat=round(float(np.abs(lat).mean()), 3),
                   in_foot=round(float(np.mean([l['xi_in_foot'] for l in L])), 3),
                   err_lt_5cm=round(float(np.mean(err < 0.05)), 3),
                   err_lt_10cm=round(float(np.mean(err < 0.10)), 3))
    else:
        row.update(n_landings_clean=s['n_landings'], land_per_ep=s['landings_per_ep'],
                   in_foot=s['landing_xi_in_foot_frac'])
    out[name] = row
    print(row)

json.dump(out, open(os.path.join(BC, 'diag_xi_stats.json'), 'w'), indent=1)
print('saved')
