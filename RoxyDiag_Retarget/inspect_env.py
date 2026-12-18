import UnityPy, sys, collections
p = r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env = UnityPy.load(p)
c = collections.Counter()
for o in env.objects:
    c[str(o.type.name)] += 1
print("TOTAL", sum(c.values()))
for k, v in c.most_common(): print(k, v)
