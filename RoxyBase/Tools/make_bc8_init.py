import torch
src=r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt"
out=r"C:\SAIRON\RoxyBase\results\bc8_init\RoxyStance\checkpoint.pt"
import os; os.makedirs(os.path.dirname(out),exist_ok=True)
ck=torch.load(src,map_location="cpu",weights_only=False)
pol=ck["Policy"]
k="action_model._continuous_distribution.mu.weight"; b="action_model._continuous_distribution.mu.bias"
with torch.no_grad():
    pol[k].mul_(3.0); pol[b].mul_(3.0)
torch.save(ck,out)
print("bc8_init ok: mu scaled x3")
