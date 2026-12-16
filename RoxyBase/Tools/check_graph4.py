import onnx
from onnx import numpy_helper
m=onnx.load(r"C:\SAIRON\RoxyBase\results\emit_bc8\RoxyStance\RoxyStance-1972.onnx")
names=[n.name for n in m.graph.node]
for i,n in enumerate(m.graph.node):
    if n.op_type=="Constant":
        for a in n.attribute:
            if a.name=="value":
                arr=numpy_helper.to_array(a.t)
                print("node",i,n.name,"const shape",arr.shape,"val",arr.reshape(-1)[:4])
