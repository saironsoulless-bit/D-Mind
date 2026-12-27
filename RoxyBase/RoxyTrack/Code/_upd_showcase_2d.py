p='make_demo_showcase.py'; s=open(p,encoding='utf-8').read()
s=s.replace("    walk = json.load(open(os.path.join(P, 'stage2b_stand.json'), encoding='utf-8'))","    walk_b = json.load(open(os.path.join(P, 'stage2b_stand.json'), encoding='utf-8'))\n    walk_d = json.load(open(os.path.join(P, 'stage2d_ck100k_stand.json'), encoding='utf-8'))")
s=s.replace("    assert idle['order'] == walk['order'] and idle['bones'] == walk['bones'], 'order/bones mismatch'","    assert idle['order'] == walk_b['order'] == walk_d['order'] and idle['bones'] == walk_b['bones'] == walk_d['bones'], 'order/bones mismatch'")
old="""    ie = dict(idle['episodes'][0]); we = dict(walk['episodes'][0])"""
new="""    ie = dict(idle['episodes'][0]); we = dict(walk_b['episodes'][0]); wd = dict(walk_d['episodes'][0])"""
s=s.replace(old,new)
old2="""    out = {'bones': idle['bones'], 'order': idle['order'], 'episodes': [ie, we],"""
new2="""    wd['ckpt'] = 'stage2d ck100k — ХОДИТ (лучшее демо)'
    wd['clip'] = 'ХОДЬБА со стойки (3.70 с, .208 м/с, .759 м, 4 шага, lift .041)'
    wd['summary'] = {'survival_s': 3.70, 'vfwd': 0.208, 'dist_m': 0.759, 'gait_cycle': 1.0, 'alt': 4, 'lift': 0.041}
    out = {'bones': idle['bones'], 'order': idle['order'], 'episodes': [ie, we, wd],"""
s=s.replace(old2,new2)
s=s.replace("'Roxy demo: стоит 12.03 s (distill MVP) + ходит 3.73 s / 3 шага / .74 м (stage2b)'","'Roxy demo: стоит 12.67 s (distill MVP) + ходит 3.73 s / 3 шага / .74 м (stage2b) + 3.70 s /.208/.759 м / 4 шага / lift .041 (stage2d ck100k)'")
open(p,'w',encoding='utf-8').write(s); print('showcase updated')
