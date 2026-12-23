import numpy as np, os, time
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
# estimate storage: one SOMA clip family
d=np.load(V+r"\Code\_bench_soma.npz"); N=len(d["local_quat"])
print("SOMA bench N",N,"local",d["local_quat"].nbytes,"root",d["root_pos"].nbytes)
# estimate for full: total out frames ~34.5M -> local 21*4*4 bytes = 336 B/frame + root 12 = 348 B -> GB
for bytes_per in (348, 87*4, 87*4+4):
    print("at %d B/frame: %.1f GB for 34.5M frames"%(bytes_per, bytes_per*34.5e6/1e9))
