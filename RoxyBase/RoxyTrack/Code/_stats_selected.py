import csv, collections
rows=list(csv.DictReader(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\manifest.csv",encoding="utf-8-sig")))
keep={"LAFAN1","CMU_MoCap","BandaiNamco","SomaUniform","100STYLE"}
rows=[r for r in rows if r["dataset"] in keep]
print("total clips",len(rows))
by=collections.defaultdict(list)
for r in rows: by[r["dataset"]].append(r)
for ds,rr in by.items():
    fr=[int(x["n_frames"]) for x in rr]
    fps=collections.Counter(x["fps"] for x in rr)
    print("%-12s n=%6d maxf=%8d meanf=%6.1f total=%10d fps=%s"%(ds,len(rr),max(fr),sum(fr)/len(fr),sum(fr),dict(list(fps.items())[:3])))
print("dup_of nonempty:",sum(1 for r in rows if r.get("dup_of")))
print("retarget_ok values:",collections.Counter(r["retarget_ok"] for r in rows))
print("format:",collections.Counter(r["format"] for r in rows))
# longest clips
rows_sorted=sorted(rows,key=lambda r:-int(r["n_frames"]))[:5]
for r in rows_sorted: print("long",r["clip_id"][:60],r["n_frames"],r["fps"])
