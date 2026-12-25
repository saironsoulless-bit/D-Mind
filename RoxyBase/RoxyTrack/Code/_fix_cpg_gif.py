p='cpg_standalone.py'; s=open(p,encoding='utf-8').read()
s=s.replace("""        if record:
            qs.append(np.asarray(pos).copy()); roots.append(env.d.qpos[0:3].copy())""","""        if record:
            qs.append((np.asarray(pos).copy(), np.asarray(quat).copy())); roots.append(env.d.qpos[0:3].copy())""")
# replace broken gif block
i=s.index("    if a.gif:")
j=s.index("    print('done')")
new='''    if a.gif:
        from export_player_data import BODY_BONES, FINGER_BONES
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
        frames = []
        for k in range(len(qs)):
            pos, quat = qs[k]
            pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
            for i, n in enumerate(names):
                if n in NAMES: pol_q[i] = quat[NAMES.index(n)]
                elif n in skel: pol_q[i] = skel[n]['worldQuat']
            frames.append({"t": round(k / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(roots[k], 4).tolist(),
                                      "p": np.round(pos, 4).tolist()},
                           "ref": {"q": np.round(pol_q, 4).tolist(), "root": np.round(roots[k], 4).tolist(),
                                   "p": np.round(pos, 4).tolist()},
                           "m": {"mpjpe": 0.0, "ncon": int(nc[k]), "ncon_ref": int(nc[k]), "h": round(float(hs[k]), 3)}})
        data = {"bones": bones, "order": names,
                "episodes": [{"ckpt": "CPG standalone (zero policy)", "clip": "CPG-STAND", "frames": frames,
                              "summary": {"survival_s": out['surv_s'], "mpjpe": 0.0, "flight": 0.0}}],
                "meta": {"built": "cpg_standalone.py", "note": "CPG half-center, zero policy"}}
        json.dump(data, open(os.path.join(PLAYER, a.tag + '.json'), 'w'), separators=(',', ':'))
        from make_gif_player import screenshot_frames
        from PIL import Image
        shots = screenshot_frames(a.tag, len(frames), step=3)
        imgs = [Image.open(x).convert('P', palette=Image.ADAPTIVE) for x in shots]
        gif = os.path.join(BC, 'gif_%s.gif' % a.tag)
        imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
        arr = np.asarray(Image.open(gif).convert('RGB')).astype(float)
        print('gif %s frames %d size %s mean %.1f std %.1f' % (gif, len(imgs), Image.open(gif).size, arr.mean(), arr.std()))
        out['gif'] = os.path.basename(gif); out['gif_frames'] = len(imgs)
        json.dump(out, open(os.path.join(BC, a.tag + '.json'), 'w'), indent=1)
'''
s=s[:i]+new+s[j:]
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('gif block fixed')
