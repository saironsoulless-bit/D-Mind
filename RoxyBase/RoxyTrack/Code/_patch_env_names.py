p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\track_env.py"
s=open(p,encoding="utf-8").read()
s=s.replace('self._bids = [self.m.body(n.replace(" ", "_")).id for n in self.r.names]','self._bids = [self.m.body(n.replace(" ", "_")).id for n in NAMES]')
s=s.replace('pos[self.r.names.index("Chest")] - pos[self.r.names.index("Hips")]','pos[NAMES.index("Chest")] - pos[NAMES.index("Hips")]')
s=s.replace('np.array([pos[self.r.names.index("Left Foot"), 1], pos[self.r.names.index("Right Foot"), 1]])','np.array([pos[NAMES.index("Left Foot"), 1], pos[NAMES.index("Right Foot"), 1]])')
open(p,"w",encoding="utf-8").write(s); print("names fix")
