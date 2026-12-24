p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''from ppo_track2 import Critic, torso_up_y, ET_IDX  # noqa: E402''','''from ppo_track2 import Critic, torso_up_y, ET_IDX, EE_IDX  # noqa: E402''')
open(p,"w",encoding="utf-8").write(s); print("EE_IDX imported")
