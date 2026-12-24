p="export_player_data.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    skel = json.load(open(os.path.join(ROOT, "Data", "roxy_skeleton.json"), encoding="utf-8"))
    names = BODY_BONES + FINGER_BONES
    bones = build_bones(skel, names)''',
'''    skel = json.load(open(os.path.join(ROOT, "Data", "roxy_skeleton.json"), encoding="utf-8"))
    names = BODY_BONES + FINGER_BONES
    bones = build_bones(skel, names)
    # ТОЧНОСТЬ: локальные смещения тел 21 берём из rest-позы МОДЕЛИ (qpos0 FK), а не из json
    _e = RoxyTrackEnv()
    _e.mj.mj_resetData(_e.m, _e.d); _e.mj.mj_forward(_e.m, _e.d)
    _b = {n: _e.m.body(n.replace(" ", "_")).id for n in NAMES}
    _rp = {n: _e.d.xpos[_b[n]].copy() for n in NAMES}
    _rq = {n: _e.d.xquat[_b[n]].copy() for n in NAMES}
    for n in BODY_BONES:
        par = bones[n]["parent"]
        if par in _rp and n != "Hips":
            d = _rp[n] - _rp[par]
            bones[n] = {"parent": par, "local": [float(v) for v in _local_rot(_rq[par], d)]}
        elif n == "Hips":
            bones[n] = {"parent": None, "local": [0.0, 0.0, 0.0]}''')
if "def _local_rot(" not in s:
    s=s.replace("def qconj(q):","def _local_rot(q, v):\n    return qrot(qconj(np.asarray(q, float)), np.asarray(v, float))\n\n\ndef qconj(q):")
open(p,"w",encoding="utf-8").write(s); print("model-rest local offsets")
