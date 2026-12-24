import json
d=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_log.json'))
print('log entries',len(d)); last=d[-1]
for k in ('step','rew','kl','anchor_form','ep_anchor','gr_anchor_legs','gr_anchor_torso','gr_anchor_arms'):
    print(' ',k, last.get(k))
