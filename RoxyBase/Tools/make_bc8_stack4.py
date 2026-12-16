import torch, os
src=r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt"
out=r"C:\SAIRON\RoxyBase\results\bc8_stack4\RoxyStance\checkpoint.pt"
os.makedirs(os.path.dirname(out),exist_ok=True)
ck=torch.load(src,map_location="cpu",weights_only=False); pol=ck["Policy"]
N=4
w="network_body._body_endoder.seq_layers.0.weight"
b="network_body._body_endoder.seq_layers.0.bias"
W=pol[w]; B=pol[b]
pol[w]=torch.cat([W/N]*N, dim=1)          # 128 x 336: среднее по 4 кадрам
for k in ["network_body.observation_encoder.processors.0.normalizer.running_mean",
          "network_body.observation_encoder.processors.0.normalizer.running_variance",
          "network_body.processors.0.normalizer.running_mean",
          "network_body.processors.0.normalizer.running_variance"]:
    v=pol[k]; pol[k]=torch.cat([v]*N, dim=0)
mu_w="action_model._continuous_distribution.mu.weight"; mu_b="action_model._continuous_distribution.mu.bias"
with torch.no_grad():
    pol[mu_w].mul_(3.0); pol[mu_b].mul_(3.0)
torch.save(ck,out); print("bc8_stack4 ok:", tuple(pol[w].shape))
