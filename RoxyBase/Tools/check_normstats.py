import torch, glob
ck=torch.load(r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt",map_location="cpu",weights_only=False)
pol=ck["Policy"]
for k in sorted(pol):
    if "normalizer" in k or "normalization" in k:
        v=pol[k]
        if v.numel()<=2: print(k, v)
        else: print(k, "min",float(v.min()),"max",float(v.max()),"mean",float(v.mean()))
