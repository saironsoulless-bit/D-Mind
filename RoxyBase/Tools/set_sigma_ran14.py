import torch, math
p=r"C:\SAIRON\RoxyBase\results\ran14\RoxyStance\checkpoint.pt"
ck=torch.load(p,map_location="cpu",weights_only=False)
ck["Policy"]["action_model._continuous_distribution.log_sigma"].fill_(math.log(0.03))
torch.save(ck, p)
print("ran14 sigma 0.03 ok")
