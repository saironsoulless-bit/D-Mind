"""torque_env.py — торке-актуаторная среда Roxy (приказ 12-26 (4), вариант 2).

Использует roxy_track_v3_torque.xml (те же массы/геометрия/контакты, актуатор — motor).
Действие: a ∈ [-1,1]^48 → τ = a · max_tau (hip 750, knee 450, ankle 250, toe 60, torso 350 Нм).
obs 219 — тот же env.obs().
База (init): PD-контроллер к target углам gate_policy:
    τ_pd = kp·(a_gate − q) − kv·qd, ограничен max_tau  (это ровно старый position-серво)
Тогда obs/действие/награда — как pure-velocity, PPO учит residual к τ_pd (линейный torque-руль).
"""
import sys, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv

TORQUE_XML = os.path.join(HERE, 'roxy_track_v3_torque.xml')


class TorqueEnv(RoxyTrackEnv):
    """RoxyTrackEnv с motor-актуаторами: ctrl = момент (Нм), не угол."""

    def __init__(self, torque_xml=None, gains_xml=None):
        super().__init__()
        # перегрузить модель на torque-вариант
        from roxy_model import Roxy
        self.torque_xml = torque_xml or TORQUE_XML
        self.gains_xml = gains_xml or os.path.join(HERE, 'roxy_track_v3_pos.xml')
        self.r = Roxy(xml=self.torque_xml)
        self.m = self.r.m; self.d = self.r.d
        self.qadr = self.r.qadr; self.dadr = self.r.dadr
        self.lo = self.r.lo.copy(); self.hi = self.r.hi.copy()
        self.nu = self.r.nu
        self.max_tau = np.abs(self.m.actuator_ctrlrange[:, 1]).astype(np.float64)
        self.dt_ctrl = 1.0 / 30.0
        self.n_substeps = 16
        self.dt = self.dt_ctrl / self.n_substeps
        self.m.opt.timestep = self.dt
        self.m.opt.gravity[:] = [0, -9.81, 0]
        self.use_position_actuators = False
        from reflex_mj import Reflexes
        self._reflex = Reflexes(self)
        self._reflex.enabled = False
        # PD-база: коэффициенты исходного position-серво (kp, kv из roxy_track_v3_pos.xml)
        self.kp_pd = np.array([float(self.r.meta['joints'][i].get('kp', 0.0)) for i in range(self.nu)])
        self.kd_pd = np.zeros(self.nu)
        # означает: старый серв был kp*(ctrl−q)−kv*qd; kp/kv возьмём из позиционного XML
        self._load_pos_gains(self.gains_xml)

    def _load_pos_gains(self, xml_path=None):
        import re
        s = open(xml_path or self.gains_xml, encoding='utf-8').read()
        pat = re.compile(r'<position name="act_([A-Za-z0-9_]+)" joint="[^"]+" kp="([^"]+)" kv="([^"]+)"')
        d = {m.group(1): (float(m.group(2)), float(m.group(3))) for m in pat.finditer(s)}
        names = [j['name'] for j in self.r.joints]
        self.kp_pd = np.array([d[n][0] for n in names]); self.kd_pd = np.array([d[n][1] for n in names])

    def pd_torque(self, target_angles, q=None, qd=None):
        """τ_pd = kp(a−q) − kv·qd (как старый position-серво), clip ±max_tau. Возвращает Нм."""
        q = self.d.qpos[self.qadr] if q is None else q
        qd = self.d.qvel[self.dadr] if qd is None else qd
        tau = self.kp_pd * (np.asarray(target_angles) - q) - self.kd_pd * qd
        return np.clip(tau, -self.max_tau, self.max_tau)

    def step_tau(self, tau, target=None):
        """Один контрольный шаг (1/30 с).

        tau    — момент политики (Нм, 48), прикладывается каждый подшаг.
        target — целевые углы: тогда на КАЖДОМ подшаге добавляется PD: kp*(target−q) − kv*qd
                 (это ровно поведение исходного position-актуатора, у которого PD внутри интегратора).
        Итог: τ = clip(tau + PD, ±max_tau). При tau=0 и target=gate_policy → эквивалент старого серво.
        """
        tau = np.asarray(tau, dtype=np.float64).reshape(-1)
        for _ in range(self.n_substeps):
            if target is not None:
                q = self.d.qpos[self.qadr]; qd = self.d.qvel[self.dadr]
                t = tau + self.kp_pd * (np.asarray(target) - q) - self.kd_pd * qd
            else:
                t = tau
            self.d.ctrl[:] = np.clip(t, -self.max_tau, self.max_tau)
            if getattr(self, '_reflex', None) is not None and self._reflex.enabled:
                self._reflex.apply(self.d)
            self.mj.mj_step(self.m, self.d)
        self.frame += 1
        self.ep_steps += 1
        done = self.frame >= self.T - 1
        return self.obs(), 0.0, bool(done), {}
