import json
d=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\reward_arith_onesided.json'))
for k in ('ppo_vel_shape_3a.pt','ppo_vel_shape_3a_ck501k.pt','ppo_vel_shape_2e_ck200k.pt','ppo_vel_shape_3a_ck700k.pt'):
    for mode in ('pen','onesided'):
        o=d[k][mode]
        print('%-28s %-8s surv %5.2f vfwd %+.3f alive %.3f rew %.4f | %s'%(k,mode,o['surv'],o['vfwd'],o['alive'],o['rew'],' '.join('%s %+.3f'%(kk,vv) for kk,vv in o['terms'].items())))
print()
st=d['ppo_vel_shape_3a.pt']['onesided']; wl=d['ppo_vel_shape_2e_ck200k.pt']['onesided']
print('standing: alive*.5 = %.3f ; walking alive*.5 = %.3f'%(0.5*st['alive'],0.5*wl['alive']))
print('standing total terms sum: %.4f ; walking: %.4f'%(sum(st['terms'].values())+0.5*st['alive'], sum(wl['terms'].values())+0.5*wl['alive']))
