import numpy as np, torch, onnxruntime as ort, glob
CSV=r"C:\SAIRON\RoxyBase\Docs\dataset\dagger3.csv"
N=84
xs=[]
with open(CSV,encoding="utf-8") as f:
    f.readline()
    for line in f:
        p=line.rstrip("\n").split(",")
        if len(p)<2+N+20: continue
        v=[float(x) for x in p[2:2+N]]
        if max(abs(t) for t in v)<1e-6: continue
        xs.append(v)
X=np.asarray(xs,np.float32)[:500]
for run,ckpt in [("emit_bc8","bc8"),("emit_bc9","bc9")]:
    ck=torch.load(rf"C:\SAIRON\RoxyBase\results\{ckpt}\RoxyStance\checkpoint.pt",map_location="cpu",weights_only=False)
    pol=ck["Policy"]
    mean=pol["network_body.observation_encoder.processors.0.normalizer.running_mean"].numpy()
    var=pol["network_body.observation_encoder.processors.0.normalizer.running_variance"].numpy()
    W1=pol["network_body._body_endoder.seq_layers.0.weight"];B1=pol["network_body._body_endoder.seq_layers.0.bias"]
    W2=pol["network_body._body_endoder.seq_layers.2.weight"];B2=pol["network_body._body_endoder.seq_layers.2.bias"]
    WM=pol["action_model._continuous_distribution.mu.weight"];BM=pol["action_model._continuous_distribution.mu.bias"]
    x=torch.from_numpy(X); xn=(x-torch.from_numpy(mean))/torch.sqrt(torch.from_numpy(var))
    for act in ["swish","tanh"]:
        z=xn@W1.T+B1
        h=(z*torch.sigmoid(z)) if act=="swish" else torch.tanh(z)
        z2=h@W2.T+B2
        h2=(z2*torch.sigmoid(z2)) if act=="swish" else torch.tanh(z2)
        mu=(h2@WM.T+BM).numpy()
        p=glob.glob(rf"C:\SAIRON\RoxyBase\results\{run}\RoxyStance\*.onnx")[0]
        s=ort.InferenceSession(p,providers=["CPUExecutionProvider"])
        out=s.run(["deterministic_continuous_actions"],{s.get_inputs()[0].name:X})[0].reshape(-1,20)
        print(f"{ckpt} torch-{act:5s} vs onnx_det: |mu| {np.abs(mu).mean():.3f} |onnx| {np.abs(out).mean():.3f} diff {np.abs(out-np.clip(mu/3,-1,1)).max():.3f}")
