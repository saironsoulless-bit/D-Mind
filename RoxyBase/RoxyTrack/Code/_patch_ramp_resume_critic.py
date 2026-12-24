p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        start_iter = int(ck.get("global_step", 0)) // args.rollout
        print("resume", args.resume, "step", start_iter * args.rollout, flush=True)''',
'''        start_iter = int(ck.get("global_step", 0)) // args.rollout
        print("resume", args.resume, "step", start_iter * args.rollout, flush=True)
        _ck_critic = ck.get("critic")''')
# after critic creation: load critic
s=s.replace('''    critic = Critic(obs_dim)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)''',
'''    critic = Critic(obs_dim)
    if args.resume and _ck_critic is not None:
        try:
            critic.load_state_dict(_ck_critic); print("resume: critic restored", flush=True)
        except Exception as e:
            print("resume: critic load failed", e, flush=True)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)''')
open(p,"w",encoding="utf-8").write(s); print("resume restores critic")
