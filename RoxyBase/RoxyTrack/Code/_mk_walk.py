import re
src=open("ppo_ramp.py",encoding="utf-8").read()
s=src
# 1) таргет — только кандидаты (из stable_candidates_v2.json), train split
s=s.replace('''    bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == "train" and r["clip_id"] not in bad]''',
'''    bad = bad_clip_ids()
    _cand = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))
    _sel_ids = {c["clip_id"] for c in _cand["selected_clips"]}
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["clip_id"] in _sel_ids and r["clip_id"] not in bad]
    print("TARGET: %d candidates (walking stable set)" % len(rows), flush=True)''')
# 2) фиксированные веса C всегда (никакого schedule/adaptive)
s=s.replace('''    roll.adaptive = bool(args.adaptive)
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max''','''    roll.adaptive = False
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max''')
open("ppo_walk.py","w",encoding="utf-8").write(s); print("ppo_walk.py base written", len(s))
