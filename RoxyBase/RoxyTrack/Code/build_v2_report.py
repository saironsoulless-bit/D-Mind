"""build_v2_report.py — собирает Docs/REWARD_V2_REPORT.md из слайсов/логов v2 (после рана).

Использование: python build_v2_report.py [--partial]
Пишет таблицы eval по 100k, критерии PASS/STOP (400k interim, 800k final), список GIF.
"""
import json, os, sys, glob

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc'); DOCS = os.path.join(ROOT, 'Docs')
PREFIX = 'ppo_vel_shape_v2'


def load(name):
    p = os.path.join(BC, name)
    return json.load(open(p, encoding='utf-8')) if os.path.exists(p) else None


def fmt_row(ev):
    return ('| {step} | {surv} | {vfwd} | {disp} | {honest} | {slide} | {alt} | {lift} | {tilt} | {tmax} | '
            '{frz} | {timing} | {recm} | {rec} |').format(
        step=ev['step'], surv=ev['surv_mean'], vfwd=ev['vfwd_heading'], disp=ev['disp_mean'],
        honest=ev.get('disp_honest_mean', 0), slide=ev['slide_mean'], alt=ev['alt_filt_mean'],
        lift=ev['foot_lift_max'], tilt=ev['tilt_mean'], tmax=ev['tilt_max'], frz=ev['frozen_frac'],
        timing=ev['timing_ok'], recm=ev.get('timing_ok_moving', 0), rec=ev.get('recovery_push_rate', ev.get('recovery_rate', 0)))


def crit(ev, interim=False):
    """PASS-критерии приказа по GIF/цифрам. Возвращает (ok, [детали])."""
    d = []
    if interim:
        checks = [('disp_honest >= 0.8', ev.get('disp_honest_mean', 0) >= 0.8),
                  ('alt_filt >= 4', ev['alt_filt_mean'] >= 4),
                  ('vfwd >= 0.2', ev['vfwd_heading'] >= 0.2),
                  ('GIF: steps (визуально)', None)]
    else:
        checks = [('disp_honest >= 1.5', ev.get('disp_honest_mean', 0) >= 1.5),
                  ('alt_filt >= 6', ev['alt_filt_mean'] >= 6),
                  ('vfwd >= 0.25', ev['vfwd_heading'] >= 0.25),
                  ('slide < 0.1', ev['slide_mean'] < 0.1),
                  ('lift >= 0.04', ev['foot_lift_max'] >= 0.04),
                  ('tilt <= 25', ev['tilt_max'] <= 25),
                  ('frozen == 0', ev['frozen_frac'] == 0),
                  ('GIF: steps (визуально)', None)]
    for k, v in checks:
        if v is not None:
            d.append('%s: %s' % (k, 'OK' if v else 'FAIL'))
    return all(v for _, v in checks if v is not None), d


if __name__ == '__main__':
    sl = load(PREFIX + '_slices.json') or []
    lg = load(PREFIX + '_log.json') or []
    partial = '--partial' in sys.argv
    print('slices', len(sl), 'log', len(lg))
    for ev in sl:
        print(ev['step'], {k: ev[k] for k in ev if k not in ('step',)})
    if not sl:
        raise SystemExit('no slices yet')
    last = sl[-1]
    ok, d = crit(last, interim=(last['step'] < 400000))
    print('crit', ok, d)
