import torch, math, os
src=r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt"
out=r"C:\SAIRON\RoxyBase\results\bc8_lowsig\RoxyStance\checkpoint.pt"
os.makedirs(os.path.dirname(out),exist_ok=True)
ck=torch.load(src,map_location="cpu",weights_only=False)
ck["Policy"]["action_model._continuous_distribution.log_sigma"].fill_(math.log(0.01))
torch.save(ck,out); print("sigma 0.01 ok")
