import io, collections
p=r"C:\SAIRON\Roxy\Docs\baked.txt"
clips=[]
cur=None
with open(p,'r',encoding='utf-8',errors='replace') as f:
    for ln in f:
        if ln.startswith('CLIP '):
            if cur: clips.append(cur)
            cur={'name':ln[5:].strip(),'frames':0,'bones':0,'len':0.0,'q':0}
        elif cur is not None:
            if ln.startswith('LEN '): cur['len']=float(ln[4:])
            elif ln.startswith('FRAMES '): cur['frames']=int(ln[7:])
            elif ln.startswith('BONES '): cur['bones']=int(ln[6:])
            elif ln.startswith('BONE '): cur['bones']+=1
            elif ln.startswith('Q '): cur['q']+=1
    if cur: clips.append(cur)
print('clips',len(clips),'totalQ',sum(c['q'] for c in clips))
print('R',sum(1 for c in clips if c['name'].startswith('R_')),'W',sum(1 for c in clips if c['name'].startswith('W_')))
print('odd',[(c['name'],c['bones'],c['q']) for c in clips if c['bones'] not in (162,163)][:20])
print('frames range',min(c['frames'] for c in clips),max(c['frames'] for c in clips))
print('BONES header 163 vs actual bone count:',collections.Counter((c['bones'],c['frames']) for c in clips[:0]))
print('sample',clips[:3])
