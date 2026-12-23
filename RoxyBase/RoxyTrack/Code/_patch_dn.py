p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
s=s.replace('        LP = np.asarray(LP); RW = np.asarray(RW); DN = np.asarray(DN); VA = np.asarray(VA)','        LP = np.asarray(LP); RW = np.asarray(RW); VA = np.asarray(VA)')
open(p,"w",encoding="utf-8").write(s); print("DN removed")
