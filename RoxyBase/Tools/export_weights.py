import torch, numpy as np, json
CK=r"C:\SAIRON\RoxyBase\results\bc9\RoxyStance\checkpoint.pt"
OUT=r"C:\SAIRON\RoxyBase\Docs\bc_weights.txt"
ck=torch.load(CK,map_location="cpu",weights_only=False);pol=ck["Policy"]
g=lambda k: pol[k].detach().numpy().astype(np.float64)
mean=g("network_body.observation_encoder.processors.0.normalizer.running_mean")
var=g("network_body.observation_encoder.processors.0.normalizer.running_variance")
W1=g("network_body._body_endoder.seq_layers.0.weight");B1=g("network_body._body_endoder.seq_layers.0.bias")
W2=g("network_body._body_endoder.seq_layers.2.weight");B2=g("network_body._body_endoder.seq_layers.2.bias")
WM=g("action_model._continuous_distribution.mu.weight");BM=g("action_model._continuous_distribution.mu.bias")
with open(OUT,"w",encoding="utf-8") as f:
    f.write("# BC policy weights: 84 -> 128 -swish-> 128 -swish-> 20 (linear mu), act = clip(mu/3,-1,1)\n")
    f.write(f"obs {len(mean)}\n")
    f.write(f"hidden {W1.shape[0]}\n")
    f.write(f"act {WM.shape[0]}\n")
    for name,arr in [("mean",mean),("var",var),("W1",W1),("B1",B1),("W2",W2),("B2",B2),("WM",WM),("BM",BM)]:
        shape="x".join(str(d) for d in np.atleast_1d(arr.shape)) if arr.ndim>1 else str(arr.shape[0])
        f.write(f"{name} {shape}\n")
        flat=arr.reshape(-1)
        for i in range(0,len(flat),6):
            f.write(" ".join(f"{v:.7g}" for v in flat[i:i+6])+"\n")
print("written", OUT, "W1", W1.shape, "WM", WM.shape)
