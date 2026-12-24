p="export_player_data.py"; s=open(p,encoding="utf-8").read()
old='''    row = [x for x in csv.DictReader(open(man, encoding="utf-8")) if x["clip_id"].startswith(args.clip)][0]'''
new='''    if args.clip.lower().endswith(".npz") and os.path.exists(args.clip):
        row = {"npz": args.clip, "clip_id": os.path.basename(args.clip)}
    else:
        row = [x for x in csv.DictReader(open(man, encoding="utf-8")) if x["clip_id"].startswith(args.clip)][0]'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s)
import ast; ast.parse(s); print("export_player_data: direct npz support added")
