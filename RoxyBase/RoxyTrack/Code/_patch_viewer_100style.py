p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\Scripts\RoxyV2Viewer.cs"
s=open(p,encoding="utf-8").read()
s=s.replace('"Bandai_walk_normal_001", "SOMA_jump_and_land_heavy_001" };','"Bandai_walk_normal_001", "SOMA_jump_and_land_heavy_001", "100STYLE_Neutral_FW" };')
s=s.replace('for (int i = 0; i < CLIPS.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Load(i);','for (int i = 0; i < CLIPS.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Load(i);\n        if (CLIPS.Length > 9 && Input.GetKeyDown(KeyCode.Alpha0)) Load(9);')
open(p,"w",encoding="utf-8").write(s); print("viewer 100style added")
