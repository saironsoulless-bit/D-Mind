import numpy as np, onnxruntime as ort
CSV=r"C:\SAIRON\RoxyBase\Docs\dataset\dagger3.csv"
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
caps=np.array(sum([[c,10.0] for c in [20,20,30,30,8,8,15,15,12,12]],[]),np.float32)
for name,onnx in [("bc8","RoxyStance-1972.onnx"),("bc9","RoxyStance-1992.onnx")]:
    import glob
    run="emit_bc8" if name=="bc8" else "emit_bc9"
    path=glob.glob(rf"C:\SAIRON\RoxyBase\results\{run}\RoxyStance\{onnx}")[0]
    s=ort.InferenceSession(path,providers=["CPUExecutionProvider"])
    inp=s.get_inputs()[0].name
    out=s.run(["deterministic_continuous_actions"],{inp:X})[0].reshape(-1,20)
    err=np.abs(np.clip(out,-1,1)*caps - Y).mean()
    print(f"{name}: onnx MAE {err:.2f}°")
