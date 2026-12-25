p="export_player_data.py"; s=open(p,encoding="utf-8").read()
old='''    ap.add_argument("--start", type=int, default=0)'''
new='''    ap.add_argument("--start", type=int, default=0)
    ap.add_argument("--gate_thr", type=float, default=0.0)   # >0 = velocity gate: g*BC + (1-g)*q_rest_work, g=clip(|ref_v_xz|/thr)'''
assert old in s; s=s.replace(old,new,1)
old='''    for cp in args.ckpts:
        ck = torch.load(cp, weights_only=False)'''
new='''    qw = np.load(os.path.join(BC, "q_rest_work.npy")).astype(np.float32)
    for cp in args.ckpts:
        ck = torch.load(cp, weights_only=False)'''
assert old in s; s=s.replace(old,new,1)
old='''            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            surv += 1'''
new='''            _ob = env.obs()
            with torch.no_grad():
                a = pol(torch.as_tensor(_ob[None], dtype=torch.float32)).numpy()[0]
            if args.gate_thr > 0:
                _v = _ob[209:212]; _sp = float(np.linalg.norm(_v[[0, 2]]))
                _g = float(np.clip(_sp / args.gate_thr, 0.0, 1.0))
                a = _g * a + (1.0 - _g) * qw
            env.step(np.clip(a, env.lo, env.hi))
            surv += 1'''
assert old in s; s=s.replace(old,new,1)
open(p,"w",encoding="utf-8").write(s)

q="make_gif_player.py"; t=open(q,encoding="utf-8").read()
old='''def export(ckpt, clip, frames, out_json, start=0):
    r = subprocess.run([sys.executable, os.path.join(HERE, "export_player_data.py"),
                        "--ckpts", ckpt, "--clip", clip, "--frames", str(frames), "--out", out_json,
                        "--start", str(start)],
                       capture_output=True, text=True, cwd=HERE)'''
new='''def export(ckpt, clip, frames, out_json, start=0, gate_thr=0.0):
    cmd = [sys.executable, os.path.join(HERE, "export_player_data.py"),
           "--ckpts", ckpt, "--clip", clip, "--frames", str(frames), "--out", out_json, "--start", str(start)]
    if gate_thr > 0:
        cmd += ["--gate_thr", str(gate_thr)]
    r = subprocess.run(cmd, capture_output=True, text=True, cwd=HERE)'''
assert old in t; t=t.replace(old,new,1)
old='''    out_json = os.path.join(PLAYER, tag + ".json")
    d = export(ckpt, clip, frames, out_json, start)'''
new='''    gate_thr = float(sys.argv[6]) if len(sys.argv) > 6 else 0.0
    out_json = os.path.join(PLAYER, tag + ".json")
    d = export(ckpt, clip, frames, out_json, start, gate_thr)'''
assert old in t; t=t.replace(old,new,1)
open(q,"w",encoding="utf-8").write(t)
import ast; ast.parse(s); ast.parse(t); print("gate_thr added to exporter and gif builder")
