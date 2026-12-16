import torch, math
p=r"C:\SAIRON\RoxyBase\results\ran10\RoxyStance\checkpoint.pt"
ck=torch.load(p,map_location="cpu",weights_only=False)
k="action_model._continuous_distribution.log_sigma"
with torch.no_grad(): ck["Policy"][k].fill_(math.log(0.05))
torch.save(p,ck); print("ran10 sigma -> 0.05")
