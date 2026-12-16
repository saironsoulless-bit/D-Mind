import numpy as np, torch
CSV=r"C:\SAIRON\RoxyBase\Docs\dataset\dagger3.csv"
CK=r"C:\SAIRON\RoxyBase\results\bc7\RoxyStance\checkpoint.pt"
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
print("rows",X.shape)
caps=np.array(sum([[c,10.0] for c in [20,20,30,30,8,8,15,15,12,12]],[]),np.float32)
ck=torch.load(CK,map_location="cpu",weights_only=False);pol=ck["Policy"]
mean=pol["network_body.observation_encoder.processors.0.normalizer.running_mean"]
var=pol["network_body.observation_encoder.processors.0.normalizer.running_variance"]
W1=pol["network_body._body_endoder.seq_layers.0.weight"];B1=pol["network_body._body_endoder.seq_layers.0.bias"]
W2=pol["network_body._body_endoder.seq_layers.2.weight"];B2=pol["network_body._body_endoder.seq_layers.2.bias"]
WM=pol["action_model._continuous_distribution.mu.weight"];BM=pol["action_model._continuous_distribution.mu.bias"]
x=torch.from_numpy(X)
for name,act in [("tanh",torch.tanh),("swish",lambda z: z*torch.sigmoid(z)),("relu",torch.relu)]:
    xn=(x-mean)/torch.sqrt(var)
    h=act(xn@W1.T+B1); h=act(h@W2.T+B2); out=(h@WM.T+BM).numpy()
    err=np.abs(np.clip(out,-1,1)*caps - Y).mean()
    print(f"активация {name:5s}: MAE {err:6.2f} град")
