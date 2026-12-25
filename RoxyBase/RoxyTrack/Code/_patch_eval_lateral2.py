p='eval_ramp.py'; s=open(p,encoding='utf-8').read()
old='''    tot = 0; okc = 0; okg_tot = 0; gait_tot = 0; frozen = []; sur = []; mps = []; fls = []; rf = []'''
new='''    tot = 0; okc = 0; okg_tot = 0; gait_tot = 0; frozen = []; sur = []; mps = []; fls = []; rf = []
    lat_fp = []; lat_mn = []'''
assert old in s; s=s.replace(old,new,1)
old='''        rf += [x["ref_frac"] for x in eps if x["ref_frac"] is not None]
        out["per_clip"].append({"clip": c["clip_id"], "dataset": c["dataset"],'''
new='''        rf += [x["ref_frac"] for x in eps if x["ref_frac"] is not None]
        _lfp = [x.get("lat_frac_pos") for x in eps if x.get("lat_frac_pos") is not None]
        _lmn = [x.get("lat_margin_mean") for x in eps if x.get("lat_margin_mean") is not None]
        lat_fp += _lfp; lat_mn += _lmn
        out["per_clip"].append({"clip": c["clip_id"], "dataset": c["dataset"],
                                "lat_frac_pos_mean": (round(float(np.mean(_lfp)), 3) if _lfp else None),
                                "lat_margin_mean": (round(float(np.mean(_lmn)), 4) if _lmn else None),'''
assert old in s; s=s.replace(old,new,1)
old='''                      "ref_frac_mean": (round(float(np.mean(rf)), 2) if rf else None), "ref_frac_n": len(rf)}
    return out'''
new='''                      "ref_frac_mean": (round(float(np.mean(rf)), 2) if rf else None), "ref_frac_n": len(rf),
                      "lat_frac_pos_mean": (round(float(np.mean(lat_fp)), 3) if lat_fp else None),
                      "lat_margin_mean": (round(float(np.mean(lat_mn)), 4) if lat_mn else None)}
    return out'''
assert old in s; s=s.replace(old,new,1)
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('eval_ramp summary lateral added')
