s=open('diag_lateral.py',encoding='utf-8').read()
s=s.replace("""        out[nm] = dict(n=len(rows), surv_mean=round(float(np.mean([r['surv'] for r in rows])), 2),
                       lat_margin_min_mean=round(float(np.mean([r['lat_margin_min'] for r in rows])), 4),
                       lat_margin_mean_per_ep=round(float(np.mean([r['lat_margin_mean'] for r in rows])), 4),
                       frac_lat_positive=round(float(np.mean([r['frac_lat_pos'] for r in rows])), 2),
                       dir_lateral=len(dir_lat), dir_forward=len(dir_fwd),
                       lat_down=len(lat_neg), fwd_out=len(fwd_neg),
                       yaw_rate_mean=round(float(np.mean([r['yaw_rate_mean'] for r in rows])), 4),
                       yaw_rate_end_mean=round(float(np.mean([r['yaw_rate_end'] for r in rows])), 4),
                       step_width_mean=round(float(np.mean([r['step_width_mean'] for r in rows])), 4),
                       left_only=round(float(np.mean([r['left_only'] for r in rows])), 2),
                       right_only=round(float(np.mean([r['right_only'] for r in rows])), 2),
                       both=round(float(np.mean([r['both'] for r in rows])), 2),
                       none=round(float(np.mean([r['none'] for r in rows])), 2),
                       examples=rows[:6])""",
"""        def _m(key):
            v = [r[key] for r in rows if r[key] is not None]
            return round(float(np.mean(v)), 4) if v else None
        lat_vals = [r['lat_margin_min'] for r in rows if r['lat_margin_min'] is not None]
        out[nm] = dict(n=len(rows), surv_mean=round(float(np.mean([r['surv'] for r in rows])), 2),
                       lat_margin_min_mean=_m('lat_margin_min'),
                       lat_margin_mean_per_ep=_m('lat_margin_mean'),
                       frac_lat_positive=_m('frac_lat_pos'),
                       n_lat_valid=len(lat_vals),
                       dir_lateral=len(dir_lat), dir_forward=len(dir_fwd),
                       lat_down=len(lat_neg), fwd_out=len(fwd_neg),
                       yaw_rate_mean=_m('yaw_rate_mean'),
                       yaw_rate_end_mean=_m('yaw_rate_end'),
                       step_width_mean=_m('step_width_mean'),
                       left_only=round(float(np.mean([r['left_only'] for r in rows])), 2),
                       right_only=round(float(np.mean([r['right_only'] for r in rows])), 2),
                       both=round(float(np.mean([r['both'] for r in rows])), 2),
                       none=round(float(np.mean([r['none'] for r in rows])), 2),
                       examples=rows[:6])""")
s=s.replace("""        print('== %s (n=%d): surv %.2f | lat_margin min-mean %.4f mean %.4f frac>0 %.2f | dir lateral %d / forward %d | lat_down %d fwd_out %d | yaw mean %.3f end %.3f | step width %.3f | support L-only %.2f R-only %.2f both %.2f none %.2f' % (
            nm, len(rows), out[nm]['surv_mean'], out[nm]['lat_margin_min_mean'], out[nm]['lat_margin_mean_per_ep'],
            out[nm]['frac_lat_positive'], len(dir_lat), len(dir_fwd), len(lat_neg), len(fwd_neg),
            out[nm]['yaw_rate_mean'], out[nm]['yaw_rate_end_mean'], out[nm]['step_width_mean'],
            out[nm]['left_only'], out[nm]['right_only'], out[nm]['both'], out[nm]['none']), flush=True)""",
"""        print('== %s (n=%d): surv %.2f | lat_margin min-mean %.4f mean %.4f frac>0 %.2f (valid %d) | dir lateral %d / forward %d | lat_down %d fwd_out %d | yaw mean %.3f end %.3f | step width %.3f | support L-only %.2f R-only %.2f both %.2f none %.2f' % (
            nm, len(rows), out[nm]['surv_mean'], out[nm]['lat_margin_min_mean'] or 0, out[nm]['lat_margin_mean_per_ep'] or 0,
            out[nm]['frac_lat_positive'] or 0, out[nm]['n_lat_valid'], len(dir_lat), len(dir_fwd), len(lat_neg), len(fwd_neg),
            out[nm]['yaw_rate_mean'] or 0, out[nm]['yaw_rate_end_mean'] or 0, out[nm]['step_width_mean'] or 0,
            out[nm]['left_only'], out[nm]['right_only'], out[nm]['both'], out[nm]['none']), flush=True)""")
open('diag_lateral.py','w',encoding='utf-8').write(s)
print('patched None handling')
