import torch, numpy as np
for src,out in [(r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt", r"C:\SAIRON\RoxyBase\Docs\bc_weights_bc8.txt")]:
    ck=torch.load(src,map_location="cpu",weights_only=False);pol=ck["Policy"]
    g=lambda k: pol[k].detach().numpy().astype(np.float64)
    mean=g("network_body.observation_encoder.processors.0.normalizer.running_mean")
    var=g("network_body.observation_encoder.processors.0.normalizer.running_variance")
    W1=g("network_body._body_endoder.seq_layers.0.weight");B1=g("network_body._body_endoder.seq_layers.0.bias")
    W2=g("network_body._body_endoder.seq_layers.2.weight");B2=g("network_body._body_endoder.seq_layers.2.bias")
    WM=g("action_model._continuous_distribution.mu.weight");BM=g("action_model._continuous_distribution.mu.bias")
    with open(out,"w",encoding="utf-8") as f:
        f.write("# BC8\n")
        f.write(f"obs {len(mean)}\nhidden {W1.shape[0]}\nact {WM.shape[0]}\n")
        for name,arr in [("mean",mean),("var",var),("W1",W1),("B1",B1),("W2",W2),("B2",B2),("WM",WM),("BM",BM)]:
            f.write(f"{name} {'x'.join(map(str,arr.shape)) if arr.ndim>1 else arr.shape[0]}\n")
            flat=arr.reshape(-1)
            for i in range(0,len(flat),6): f.write(" ".join(f"{v:.7g}" for v in flat[i:i+6])+"\n")
    print("ok", out)
