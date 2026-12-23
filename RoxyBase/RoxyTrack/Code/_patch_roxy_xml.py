p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\roxy_model.py"
s=open(p,encoding="utf-8").read()
s=s.replace("class Roxy:\n    def __init__(self):\n        import mujoco\n        self.mj = mujoco\n        self.meta = json.load(open(META, encoding=\"utf-8\"))\n        self.m = mujoco.MjModel.from_xml_path(XML)",
"POS_XML = os.path.join(HERE, \"roxy_track_v3_pos.xml\")\n\n\nclass Roxy:\n    def __init__(self, xml=None):\n        import mujoco\n        self.mj = mujoco\n        self.meta = json.load(open(META, encoding=\"utf-8\"))\n        self.m = mujoco.MjModel.from_xml_path(xml or POS_XML)")
open(p,"w",encoding="utf-8").write(s); print("Roxy xml param ok")
