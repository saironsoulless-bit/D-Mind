import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, reward_dm as R
q0=np.array([[1.0,0,0,0]]*21); p0=np.zeros((21,3))
base=dict(root_vel=np.zeros(6),ref_root_vel=np.zeros(6),root_pos=np.zeros(3),ref_root_pos=np.zeros(3),ee_err=np.zeros(6),com_err=np.zeros(3),joint_vel_err=np.zeros(48),cp_err=np.zeros(2),ncon_err=0.0,ncon_pol=6,ncon_ref=6)
c=R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**base)
ok=0; fail=[]
def chk(n,c_,extra=None):
    global ok
    if c_: ok+=1
    else: fail.append((n,extra))
chk('perfect>1', R.total(c)>1.0)
chk('keys', all(k in c for k in ('r_root_pos','r_root_vel','r_cp','r_contact','flight_pen')))
# root pos error снижает
b=dict(base); b['root_pos']=np.array([0.5,0,0]); chk('root pos lowers', R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))<R.total(c)-0.1)
# flight penalty
b=dict(base); b['ncon_pol']=1; b['ncon_ref']=6; b['ncon_err']=5.0
chk('flight lowers a lot', R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))<R.total(c)-0.3)
# ncon_ref=0 -> no penalty (legit flight)
b=dict(base); b['ncon_pol']=0; b['ncon_ref']=0; b['ncon_err']=0.0
chk('ref flight no penalty', abs(R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))-R.total(c))<1e-6)
# cp err lowers
b=dict(base); b['cp_err']=np.array([0.3,0]); chk('cp lowers', R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))<R.total(c)-0.03)


# ================= ОБЯЗАТЕЛЬНЫЕ ТЕСТЫ ПРОТИВ SILENT BUG =================
# (1) покрытие ключей: все термы, которые считаются, ОБЯЗАНЫ быть в dict
EXPECTED_KEYS = {"e_pos", "e_rot", "r_pose", "r_pos", "r_rot", "gate", "r_v", "r_ee", "r_com",
                 "r_alive", "r_tilt", "r_foot", "r_jerk", "lam_reg",
                 "r_root_pos", "r_root_vel", "r_cp", "r_contact", "flight_pen"}
missing = EXPECTED_KEYS - set(c.keys())
extra = set(c.keys()) - EXPECTED_KEYS
chk("keys: нет пропущенных термов", not missing, missing)
chk("keys: нет неизвестных термов", not extra, extra)

# (2) total() = НЕЗАВИСИМО пересчитанная формула по документированным весам
def expected_total(k):
    reg = k["lam_reg"] * (R.W_TILT * k["r_tilt"] + R.W_FOOT * k["r_foot"] - R.W_JERK * k["r_jerk"])
    track = (R.W_POSE * k["r_pose"] + R.W_VEL * k["r_v"] + R.W_EE * k["r_ee"] + R.W_COM * k["r_com"]
             + 0.15 * k["r_root_pos"] + 0.15 * k["r_root_vel"]
             + R.W_CP * k["r_cp"] + R.W_CONTACT * k["r_contact"] - R.W_FLIGHT * k["flight_pen"])
    return track + R.W_ALIVE * k["r_alive"] + reg
chk("total == формула (perfect)", abs(R.total(c) - expected_total(c)) < 1e-9,
    (R.total(c), expected_total(c)))

# (3) mutation-тест: КАЖДЫЙ терм должен реально влиять на total (иначе он не подключён)
MUT = {
    "r_root_pos": dict(root_pos=np.array([0.6, 0, 0])),
    "r_root_vel": dict(root_vel=np.array([3.0, 0, 0, 0, 0, 0])),
    "r_cp": dict(cp_err=np.array([0.5, 0.5])),
    "r_contact": dict(ncon_pol=0, ncon_ref=6, ncon_err=6.0),
    "r_pose": dict(ref_pos=np.ones((21, 3)) * 0.5),
}
base_total = R.total(c)
for name, override in MUT.items():
    kw = dict(base); kw.update(override)
    if name == "r_pose":
        cc = R.components(np.zeros((21, 3)), kw.pop("ref_pos"), q0, q0, 0, [0, 0], np.zeros(48), np.zeros(48), **kw)
    else:
        cc = R.components(p0, p0, q0, q0, 0, [0, 0], np.zeros(48), np.zeros(48), **kw)
    chk("mutation: %s влияет на total" % name, abs(R.total(cc) - base_total) > 1e-6,
        (R.total(cc), base_total))
    chk("mutation: %s пересчёт совпадает" % name, abs(R.total(cc) - expected_total(cc)) < 1e-9)

# (4) защита от «терм есть, но вес 0»
for nm, w in (("W_POSE", R.W_POSE), ("W_VEL", R.W_VEL), ("W_EE", R.W_EE), ("W_COM", R.W_COM),
              ("W_CP", R.W_CP), ("W_CONTACT", R.W_CONTACT), ("W_FLIGHT", R.W_FLIGHT),
              ("W_ALIVE", R.W_ALIVE), ("W_TILT", R.W_TILT), ("W_FOOT", R.W_FOOT), ("W_JERK", R.W_JERK)):
    chk("вес %s > 0" % nm, w > 0, w)

print("PASS",ok,"FAIL",fail)
