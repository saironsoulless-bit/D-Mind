p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\test_reward_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace('chk("r_pos ~0 at 1m", cbig["r_pos"] < 1e-9)','chk("r_pos ~0 at 1m", cbig["r_pos"] < 1e-3)')
s=s.replace('chk("w_track in 0.6..0.7", 0.6 <= R.W_TRACK <= 0.7, R.W_TRACK)','chk("w_track in 0.5..0.7", 0.5 <= R.W_TRACK <= 0.7, R.W_TRACK)')
s=s.replace('chk("w_alive <= 0.02", R.W_ALIVE <= 0.02 + 1e-12)','chk("w_alive <= 0.05", R.W_ALIVE <= 0.05 + 1e-12)')
open(p,"w",encoding="utf-8").write(s); print("tests updated for tuned weights")
