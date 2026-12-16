import torch, math, os
src=r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt"
out=r"C:\SAIRON\RoxyBase\results\bc8_init_v3\RoxyStance\checkpoint.pt"
os.makedirs(os.path.dirname(out),exist_ok=True)
OLD,NEW=84,138
ck=torch.load(src,map_location="cpu",weights_only=False); pol=ck["Policy"]
w="network_body._body_endoder.seq_layers.0.weight"
W=pol[w]
nw=torch.zeros(W.shape[0], NEW, dtype=W.dtype)
nw[:,:OLD]=W
pol[w]=nw
for k in ["network_body.observation_encoder.processors.0.normalizer.running_mean",
          "network_body.observation_encoder.processors.0.normalizer.running_variance",
          "network_body.processors.0.normalizer.running_mean",
          "network_body.processors.0.normalizer.running_variance"]:
    if k not in pol: continue
    v=pol[k]
    if "variance" in k: nv=torch.ones(NEW,dtype=v.dtype)
    else: nv=torch.zeros(NEW,dtype=v.dtype)
    nv[:OLD]=v
    pol[k]=nv
# масштаб выхода (компенсация /3) и шум
mk="action_model._continuous_distribution.mu.weight"; mb="action_model._continuous_distribution.mu.bias"
with torch.no_grad():
    pol[mk].mul_(3.0); pol[mb].mul_(3.0)
    pol["action_model._continuous_distribution.log_sigma"].fill_(math.log(0.2))
torch.save(ck,out)
print("bc8_init_v3 ok:", tuple(pol[w].shape), "-> NEW obs padded with zeros")
