p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\Scripts\RoxyV2Viewer.cs"
s=open(p,encoding="utf-8").read()
if "if (Physics.simulationMode != SimulationMode.Script)" not in s:
    s=s.replace("    void Update()\n    {\n", "    void Update()\n    {\n        if (Physics.simulationMode != SimulationMode.Script) Physics.simulationMode = SimulationMode.Script;\n")
open(p,"w",encoding="utf-8").write(s); print("physics force patch")
