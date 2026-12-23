p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
# root terms + termination
s=s.replace('''        mv = np.concatenate([env.d.qvel[0:3], env.d.qvel[3:6]])''','''        mv = np.concatenate([env.d.qvel[0:3], env.d.qvel[3:6]])
        mroot = env.d.qpos[0:3].copy()
        rroot_pos, rroot_vel, _rq1 = env._ref_root(t)''')
s=s.replace('''                          root_vel=mv, ref_root_vel=rv, alive=float(env.d.qpos[1]) >= 0.30)''',
'''                          root_vel=mv, ref_root_vel=rv, alive=float(env.d.qpos[1]) >= 0.30,
                          root_pos=mroot, ref_root_pos=rroot_pos)''')
s=s.replace('''        fell = float(env.d.qpos[1]) < 0.30
        done = fell or env.frame >= env.T - 1 or self.steps >= self.max_steps''',
'''        fell = float(env.d.qpos[1]) < 0.30
        # терминация по качеству трекинга: ушли от референса — эпизод окончен (запрет «читерства»)
        bad_track = c["e_pos"] > args_mpjpe_term
        low = float(env.d.qpos[1]) < args_h_term
        done = fell or bad_track or low or env.frame >= env.T - 1 or self.steps >= self.max_steps''')
open(p,"w",encoding="utf-8").write(s)

# globals for termination thresholds
s=open(p,encoding="utf-8").read()
s=s.replace('EXCL = {"100STYLE"}','EXCL = {"100STYLE"}\nargs_mpjpe_term = 0.50   # м\nargs_h_term = 0.60       # м (высота таза)')
open(p,"w",encoding="utf-8").write(s); print("ppo: root terms + termination (MPJPE>0.5 or h<0.6)")
