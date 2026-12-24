p="measure_stand_components.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        for k in range(150):
            with torch.no_grad():
                a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            a_np=np.clip(a,env.lo,env.hi)
            obs,rew,term,trunc,c,ncp,ncr=roll.step(a_np)
            if term or trunc: break
        ec=roll.ep_contrib
        for k in ('alive','prog','pose','anchor','contact','other','steps'): agg[k]+=ec[k]/n_ep
        agg['return']+=rew/n_ep; agg['surv']+=(k+1)/30.0/n_ep''',
'''        nsteps=0
        for _k in range(150):
            with torch.no_grad():
                a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            a_np=np.clip(a,env.lo,env.hi)
            obs,rew,term,trunc,c,ncp,ncr=roll.step(a_np)
            nsteps+=1
            if term or trunc: break
        ec=roll.ep_contrib
        for kk in ('alive','prog','pose','anchor','contact','other','steps'): agg[kk]+=ec[kk]/n_ep
        agg['return']+=rew/n_ep; agg['surv']+=nsteps/30.0/n_ep''')
open(p,"w",encoding="utf-8").write(s); print("fixed")
