import torch, math
p=r"C:\SAIRON\RoxyBase\results\ran10\RoxyStance\checkpoint.pt"
ck=torch.load(p,map_location="cpu",weights_only=False)
k="action_model._continuous_distribution.log_sigma"
print("sigma now:", float(torch.exp(ck["Policy"][k]).mean()))
