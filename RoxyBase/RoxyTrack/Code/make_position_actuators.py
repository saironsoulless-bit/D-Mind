"""make_position_actuators.py — конвертирует motor-актуаторы roxy_track_v3.xml в position-актуаторы
(MuJoCo implicit PD: force = kp*(ctrl - q) - kv*qd, применяется внутри каждого физподшага).

Гейны: kp_i = I_i * wn^2, kv_i = 2*zeta*I_i*wn, где I_i = диагональ масс-матрицы при qpos0
(включая armature). wn=200 rad/s, zeta=1.0 — подобрано гейтом удержания rest-позы 3 с.
Результат: roxy_track_v3_pos.xml + roxy_track_v3_gains.json
"""
import json, os, re, sys
import numpy as np
import mujoco

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "roxy_track_v3.xml")
DST = os.path.join(HERE, "roxy_track_v3_pos.xml")
GAINS = os.path.join(HERE, "roxy_track_v3_gains.json")
WN = 200.0
ZETA = 1.0


def main(wn=WN, zeta=ZETA):
    sys.path.insert(0, HERE)
    from roxy_model import Roxy
    r = Roxy(xml=SRC)
    m = r.m; d = r.d
    d.qpos[:] = m.qpos0
    mujoco.mj_forward(m, d)
    M = np.zeros((m.nv, m.nv)); mujoco.mj_fullM(m, d, M)
    inertia = np.diag(M)[r.dadr]
    kp = inertia * wn * wn
    kv = 2.0 * zeta * inertia * wn
    xml = open(SRC, encoding="utf-8").read()
    idx = {j["name"]: i for i, j in enumerate(r.joints)}

    def repl(mo):
        nm = mo.group(1); i = idx[nm]
        lo, hi = float(r.lo[i]), float(r.hi[i])
        mf = float(abs(m.actuator_ctrlrange[i, 1]))
        return ('<position name="act_%s" joint="%s" kp="%.6f" kv="%.6f" ctrlrange="%.6f %.6f" '
                'ctrllimited="true" forcelimited="true" forcerange="%.3f %.3f"/>' % (nm, nm, kp[i], kv[i], lo, hi, -mf, mf))

    xml2 = re.sub(r'<motor name="act_([A-Za-z0-9_]+)" joint="[^"]+"[^>]*/>', repl, xml)
    assert "<motor" not in xml2
    open(DST, "w", encoding="utf-8").write(xml2)
    json.dump({"wn": wn, "zeta": zeta, "inertia": inertia.tolist(), "kp": kp.tolist(), "kv": kv.tolist(),
               "joints": [j["name"] for j in r.joints],
               "note": "MuJoCo position actuator = implicit PD applied every physics substep; ctrl=target angle, clipped to joint limits"},
              open(GAINS, "w", encoding="utf-8"), indent=1)
    print("position actuators:", len(kp), "kp range %.1f..%.1f" % (kp.min(), kp.max()), "->", DST)


if __name__ == "__main__":
    main()
