import numpy as np, torch
CSV=r"C:\SAIRON\RoxyBase\Docs\dataset\stab_dataset.csv"
CK=r"C:\SAIRON\RoxyBase\results\bc1\RoxyStance\checkpoint.pt"
N_OBS,N_ACT=84,20
def load(n=20000):
    xs,ys=[],[]
    with open(CSV,encoding="utf-8") as f:
        f.readline()
        for line in f:
            p=line.rstrip("\n").split(",")
            if len(p)<2+N_OBS+N_ACT: continue
            v=[float(x) for x in p[2:2+N_OBS+N_ACT]]
            xs.append(v[:N_OBS]); ys.append(v[N_OBS:])
            if len(xs)>=n: break
    return np.asarray(xs,np.float32),np.asarray(ys,np.float32)
X,Y=load()
caps=np.array(sum([[c,4.0] for c in [20,20,30,30,8,8,8,8,6,6]],[]),np.float32)
Y=Y/caps
ck=torch.load(CK,map_location="cpu",weights_only=False);pol=ck["Policy"]
mean=pol["network_body.observation_encoder.processors.0.normalizer.running_mean"]
var=pol["network_body.observation_encoder.processors.0.normalizer.running_variance"]
W1=pol["network_body._body_endoder.seq_layers.0.weight"];B1=pol["network_body._body_endoder.seq_layers.0.bias"]
W2=pol["network_body._body_endoder.seq_layers.2.weight"];B2=pol["network_body._body_endoder.seq_layers.2.bias"]
WM=pol["action_model._continuous_distribution.mu.weight"];BM=pol["action_model._continuous_distribution.mu.bias"]
def run(Xin):
    h=torch.tanh(torch.from_numpy(Xin)@W1.T+B1); h=torch.tanh(h@W2.T+B2); return (h@WM.T+BM).numpy()
Xtorch=torch.from_numpy(X)
once=((Xtorch-mean)/torch.sqrt(var)).numpy()
twice=((torch.from_numpy(once)-mean)/torch.sqrt(var)).numpy()
for name,Xin in [("без нормировки",X),("один раз",once),("дважды",twice)]:
    p=run(Xin); err=np.abs(p-Y)*caps
    print(f"{name:16s}: MAE {err.mean():7.2f} град, max {err.max():7.1f}")
