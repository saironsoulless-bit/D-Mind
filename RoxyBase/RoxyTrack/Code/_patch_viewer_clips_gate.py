p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\Scripts\RoxyV2Viewer.cs"
s=open(p,encoding="utf-8").read()
s=s.replace('static readonly string[] CLIPS = { "R_Walking", "R_Dwarf_Idle", "R_Fast_Run", "LAFAN1_walk1_subject1" };',
'static readonly string[] CLIPS = { "R_Walking", "R_Dwarf_Idle", "R_Fast_Run", "LAFAN1_walk1_subject1", "CMU_02_01_walk", "CMU_02_03_run", "LAFAN1_run1_subject2", "Bandai_walk_normal_001", "SOMA_jump_and_land_heavy_001" };')
s=s.replace('[1..3] clip','[1..9] clip')
open(p,"w",encoding="utf-8").write(s); print("clips list patched")
