import onnx
from onnx import numpy_helper
m=onnx.load(r"C:\SAIRON\RoxyBase\results\emit_bc8\RoxyStance\RoxyStance-1972.onnx")
for init in m.graph.initializer:
    if init.name.startswith("/") or "Constant" in init.name or "Clip" in init.name:
        a=numpy_helper.to_array(init)
        print(init.name, a.reshape(-1)[:4])
