import numpy as np, torch, onnxruntime as ort
CSV=r"C:\SAIRON\RoxyBase\Docs\dataset\dagger3.csv"
CK=r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt"
ONNX=r"C:\SAIRON\RoxyBase\results\emit_bc8\RoxyStance\RoxyStance-1972.onnx"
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
X=np.asarray(xs,np.float32)[:200]
ck=torch.load(CK,map_location="cpu",weights_only=False);pol=ck["Policy"]
mean=pol["network_body.observation_encoder.processors.0.normalizer.running_mean"].numpy()
var=pol["network_body.observation_encoder.processors.0.normalizer.running_variance"].numpy()
W1=pol["network_body._body_endoder.seq_layers.0.weight"];B1=pol["network_body._body_endoder.seq_layers.0.bias"]
W2=pol["network_body._body_endoder.seq_layers.2.weight"];B2=pol["network_body._body_endoder.seq_layers.2.bias"]
WM=pol["action_model._continuous_distribution.mu.weight"];BM=pol["action_model._continuous_distribution.mu.bias"]
x=torch.from_numpy(X); xn=(x-torch.from_numpy(mean))/torch.sqrt(torch.from_numpy(var))
z=xn@W1.T+B1; h=z*torch.sigmoid(z); z=h@W2.T+B2; h=z*torch.sigmoid(z); mu=(h@WM.T+BM).numpy()
sess=ort.InferenceSession(ONNX, providers=["CPUExecutionProvider"])
inp=sess.get_inputs()[0].name
names=[o.name for o in sess.get_outputs()]
out_d=sess.run(["deterministic_continuous_actions"], {inp: X})[0].reshape(-1,20)
out_c=sess.run(["continuous_actions"], {inp: X})[0].reshape(-1,20)
print("shape det", out_d.shape)
for name,cand in [("mu",mu),("tanh(mu)",np.tanh(mu))]:
    print(f"onnx_det vs {name}: max {np.abs(out_d-cand).max():.3f}")
print("пример out_d[0][:5]", np.round(out_d[0][:5],3))
print("пример mu[0][:5]   ", np.round(mu[0][:5],3))
print("нормы: onnx_det", np.abs(out_d).mean(), "mu", np.abs(mu).mean())
