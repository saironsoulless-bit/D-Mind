import torch
ck=torch.load(r"C:\SAIRON\RoxyBase\results\ran10\RoxyStance\checkpoint.pt",map_location="cpu",weights_only=False)
print("step", int(ck.get("global_step",0)))
