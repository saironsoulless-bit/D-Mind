import onnx
from onnx import numpy_helper
m=onnx.load(r"C:\SAIRON\RoxyBase\results\emit_bc8\RoxyStance\RoxyStance-1972.onnx")
for i,n in enumerate(m.graph.node):
    if i>=10:
        print(i, n.op_type, n.name, "in:", list(n.input), "out:", list(n.output))
print("--- initializers (tail) ---")
for init in m.graph.initializer:
    a=numpy_helper.to_array(init)
    if a.size<=8: print(init.name, a)
