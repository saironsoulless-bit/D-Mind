import onnx
m=onnx.load(r"C:\SAIRON\RoxyBase\results\emit_bc7\RoxyStance\RoxyStance-1976.onnx")
from collections import Counter
print(Counter(n.op_type for n in m.graph.node))
for n in m.graph.node:
    if n.op_type in ("Tanh","Sigmoid","Sqrt","Div","Sub","Mul","Add","Erf","Relu","Softplus"):
        pass
print([ (n.op_type, n.name) for n in m.graph.node][:60])
