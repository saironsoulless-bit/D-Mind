p="gif_dual.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    r = getattr(render, "_r", None)
    if r is None:
        r = env.mj.Renderer(env.m, 400, 320, False)
        render._r = r''','''    r = getattr(render, "_r", None)
    if r is None:
        r = env.mj.Renderer(env.m, 400, 320, False)
        # КРИТИЧНО: scene.maxgeom по умолчанию 0 -> сцена пустая -> чёрные кадры
        if int(r.scene.maxgeom) < env.m.ngeom + 100:
            r.scene.maxgeom = max(2000, int(env.m.ngeom) + 500)
        render._r = r''')
# флаг: не перезаписывать чек-лист
s=s.replace('''    json.dump(chk, open(os.path.join(BC, "gif_%s_checklist.json" % name), "w"), indent=1)''',
'''    _keep = os.environ.get("KEEP_CHECKLIST") == "1"
    if not _keep:
        json.dump(chk, open(os.path.join(BC, "gif_%s_checklist.json" % name), "w"), indent=1)''')
open(p,"w",encoding="utf-8").write(s); print("maxgeom fix + KEEP_CHECKLIST")
