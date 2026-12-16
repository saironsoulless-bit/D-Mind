import torch, math
p=r"C:\SAIRON\RoxyBase\results\bc8_stack4\RoxyStance\checkpoint.pt"
ck=torch.load(p,map_location="cpu",weights_only=False)
k="action_model._continuous_distribution.log_sigma"
with torch.no_grad():
    ck["Policy"][k].fill_(math.log(0.2))
torch.save(ck,p)
print("sigma set to 0.2 (log_sigma=%.3f)" % math.log(0.2))
