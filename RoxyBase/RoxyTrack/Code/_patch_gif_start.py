p="export_player_data.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    ap.add_argument("--out", default=os.path.join(OUTDIR, "player_data.json"))''',
'''    ap.add_argument("--out", default=os.path.join(OUTDIR, "player_data.json"))
    ap.add_argument("--start", type=int, default=0)''')
s=s.replace('''        env.reset(frame=0)
        frames = []
        surv = 0''','''        env.reset(frame=int(args.start))
        frames = []
        surv = 0''')
open(p,"w",encoding="utf-8").write(s)

q="make_gif_player.py"
t=open(q,encoding="utf-8").read()
t=t.replace('''def export(ckpt, clip, frames, out_json):
    r = subprocess.run([sys.executable, os.path.join(HERE, "export_player_data.py"),
                        "--ckpts", ckpt, "--clip", clip, "--frames", str(frames), "--out", out_json],
                       capture_output=True, text=True, cwd=HERE)''',
'''def export(ckpt, clip, frames, out_json, start=0):
    r = subprocess.run([sys.executable, os.path.join(HERE, "export_player_data.py"),
                        "--ckpts", ckpt, "--clip", clip, "--frames", str(frames), "--out", out_json,
                        "--start", str(start)],
                       capture_output=True, text=True, cwd=HERE)''')
t=t.replace('''    frames = int(sys.argv[4]) if len(sys.argv) > 4 else 150
    out_json = os.path.join(PLAYER, tag + ".json")
    d = export(ckpt, clip, frames, out_json)''',
'''    frames = int(sys.argv[4]) if len(sys.argv) > 4 else 150
    start = int(sys.argv[5]) if len(sys.argv) > 5 else 0
    out_json = os.path.join(PLAYER, tag + ".json")
    d = export(ckpt, clip, frames, out_json, start)''')
open(q,"w",encoding="utf-8").write(t); print("start-frame option added to exporter and gif builder")
