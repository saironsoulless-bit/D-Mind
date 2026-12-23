p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
# save full state
s=s.replace('''        torch.save({"state_dict": actor.state_dict(), "obs_dim": ck["obs_dim"], "act_dim": ck["act_dim"], "hidden": ck["hidden"],
                    "log_std": actor.log_std.detach().numpy().tolist(), "iter": start_iter + it + 1,
                    "note": "PPO from BC (v4, 100STYLE excl)"}, args.out)''',
'''        torch.save({"state_dict": actor.state_dict(), "critic": critic.state_dict(),
                    "opt": opt.state_dict(), "obs_dim": ck["obs_dim"], "act_dim": ck["act_dim"], "hidden": ck["hidden"],
                    "log_std": actor.log_std.detach().numpy().tolist(), "iter": start_iter + it + 1,
                    "global_step": gstep, "note": "PPO from BC (v4, 100STYLE excl)"}, args.out)''')
# load critic+opt on resume
s=s.replace('''        start_iter = int(ck.get("iter", 0))
        print("resume from", args.resume, "iter", start_iter, flush=True)''',
'''        start_iter = int(ck.get("iter", 0))
        print("resume from", args.resume, "iter", start_iter, flush=True)''')
s=s.replace('''    critic = Critic(ck["obs_dim"])
    critic.mean.copy_(actor.mean); critic.std.copy_(actor.std)''',
'''    critic = Critic(ck["obs_dim"])
    critic.mean.copy_(actor.mean); critic.std.copy_(actor.std)
    if args.resume and "critic" in ck:
        try:
            critic.load_state_dict(ck["critic"]); print("resume: critic restored", flush=True)
        except Exception as e:
            print("resume: critic load failed", e, flush=True)''')
s=s.replace('''    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)''',
'''    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    if args.resume and "opt" in ck:
        try:
            opt.load_state_dict(ck["opt"]); print("resume: optimizer restored", flush=True)
        except Exception as e:
            print("resume: opt load failed", e, flush=True)''')
open(p,"w",encoding="utf-8").write(s); print("full checkpoint save/load")
