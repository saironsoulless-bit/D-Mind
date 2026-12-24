import csv, re, collections
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\manifest.csv',encoding='utf-8-sig')))
by=collections.defaultdict(list)
for r in man: by[r['dataset']].append(r)
for ds,lst in by.items():
    cnt=collections.Counter(); fing=0; n=0
    for r in lst[::max(1,len(lst)//15)][:15]:
        try:
            t=open(r['source_path'],encoding='utf-8',errors='replace').read(300000)
            nj=len(re.findall(r'\bJOINT\b',t))+1
            cnt[nj]+=1
            if re.search(r'Thumb|Index|Middle|Pinky|Ring',t): fing+=1
            n+=1
        except Exception: pass
    print("%-12s sampled %d, joint counts %s, with fingers %d"%(ds,n,dict(cnt),fing))
