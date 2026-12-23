p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\track_env.py"
s=open(p,encoding="utf-8").read()
if "def bad_clip_ids" not in s:
    s=s.replace('DATA = os.path.join(os.path.dirname(HERE), "Data", "dataset_v3")','DATA = os.path.join(os.path.dirname(HERE), "Data", "dataset_v4")')
    s=s.replace('MAN = os.path.join(DATA, "dataset_manifest.csv")',
'''MAN = os.path.join(DATA, "dataset_manifest.csv")


def bad_clip_ids():
    """Клипы с мусорными данными (|root_pos|>20 м, NaN) — исключаются из обучения."""
    pth = os.path.join(DATA, "bad_clips.txt")
    if not os.path.exists(pth):
        return set()
    out = set()
    for line in open(pth, encoding="utf-8"):
        if "::" in line:
            out.add(line.split("::")[0].strip())
    return out''')
open(p,"w",encoding="utf-8").write(s)

q=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bc_cache.py"
t=open(q,encoding="utf-8").read()
t=t.replace("from track_env import RoxyTrackEnv  # noqa: E402","from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402")
t=t.replace('''    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == args.split]''',
'''    bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == args.split and r["clip_id"] not in bad]''')
open(q,"w",encoding="utf-8").write(t)

u=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
v=open(u,encoding="utf-8").read()
v=v.replace("from track_env import RoxyTrackEnv  # noqa: E402","from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402")
v=v.replace('''    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == "train"]''',
'''    _bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == "train" and r["clip_id"] not in _bad]''')
v=v.replace('''    rows_all = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
                if r["dataset"] not in EXCL]''',
'''    rows_all = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
                if r["dataset"] not in EXCL and r["clip_id"] not in _bad]''')
open(u,"w",encoding="utf-8").write(v)
print("filters added")
