p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\export_ref_local.py"
s=open(p,encoding="utf-8").read()
old='''        with open(os.path.join(OUT, cname + ".bin"), "wb") as fo:
            fo.write(struct.pack("<ii", N, nb))
            arr.tofile(fo)
            root.tofile(fo)'''
new='''        inter = np.concatenate([arr.reshape(N, nb * 4), root], axis=1).astype(np.float32)  # по-кадрово: local+root
        with open(os.path.join(OUT, cname + ".bin"), "wb") as fo:
            fo.write(struct.pack("<ii", N, nb))
            inter.tofile(fo)'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("export interleaved fixed")
