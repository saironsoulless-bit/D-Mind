import numpy as np, torch, onnxruntime as ort
CSV=r"C:\SAIRON\RoxyBase\Docs\dataset\dagger3.csv"
CK=r"C:\SAIRON\RoxyBase\results\bc8\RoxyStance\checkpoint.pt"
ONNX=r"C:\SAIRON\RoxyBase\results\emit_bc8\RoxyStance\RoxyStance-1972.onnx"
N,O=84,20
xs,ys=[],[]
with open(CSV,encoding="utf-8") as f:
    f.readline()
    for line in f:
        p=line.rstrip("\n").split(",")
        if len(p)<2+N+O: continue
        v=[float(x) for x in p[2:2+N+O]]
        if max(abs(t) for t in v[:N])<1e-6: continue
        xs.append(v[:N]); ys.append(v[N:])
X=np.asarray(xs,np.float32); Y=np.asarray(ys,np.float32)
print("rows", X.shape)

c=[20,20,30,30,8,8,15,15,12,12]
caps=np.array(sum([[k,10.0] for k in c],[]),np.float32)

# --- torch ---
ck=torch.load(CK,map_location="cpu",weights_only=False);pol=ck["Policy"]
mean=pol["network_body.observation_encoder.processors.0.normalizer.running_mean"].numpy()
var=pol["network_body.observation_encoder.processors.0.normalizer.running_variance"].numpy()
W1=pol["network_body._body_endoder.seq_layers.0.weight"];B1=pol["network_body._body_endoder.seq_layers.0.bias"]
W2=pol["network_body._body_endoder.seq_layers.2.weight"];B2=pol["network_body._body_endoder.seq_layers.2.bias"]
WM=pol["action_model._continuous_distribution.mu.weight"];BM=pol["action_model._continuous_distribution.mu.bias"]
x=torch.from_numpy(X); xn=(x-torch.from_numpy(mean))/torch.sqrt(torch.from_numpy(var))
z=xn@W1.T+B1; h=z*torch.sigmoid(z); z=h@W2.T+B2; h=z*torch.sigmoid(z); out_t=(h@WM.T+BM).numpy()

# --- onnx ---
sess=ort.InferenceSession(ONNX, providers=["CPUExecutionProvider"])
inp=sess.get_inputs()[0].name
print("onnx input:", inp, sess.get_inputs()[0].shape, [o.name for o in sess.get_outputs()])
names=[o.name for o in sess.get_outputs()]
idx=names.index("deterministic_continuous_actions") if "deterministic_continuous_actions" in names else names.index("continuous_actions")
r=sess.run([names[idx]], {inp: X})
out_o=np.asarray(r[0], np.float32).reshape(-1,20)

d=np.abs(out_o-out_t)
print(f"torch vs onnx: max diff {d.max():.4f}, mean {d.mean():.6f}")
err_t=np.abs(np.clip(out_t,-1,1)*caps - Y).mean()
err_o=np.abs(np.clip(out_o,-1,1)*caps - Y).mean()
print(f"MAE к стабилизатору: torch {err_t:.2f}°, onnx {err_o:.2f}°")
