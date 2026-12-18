# Quick self-test of the C# importer layout without Unity: transpose frame-major -> per bone and compare with rotations JSON.
import json, numpy as np
j=json.load(open('validated_out/W_Glamrock_Roxy_PounceAntic.unity.json',encoding='utf-8'))
r=json.load(open('validated_out/W_Glamrock_Roxy_PounceAntic.core.json',encoding='utf-8'))
B=len(j['bones']); F=j['frames']; S=np.array(j['samples'],dtype=np.float32).reshape(F,B,4)
maxd=0
for bi,b in enumerate(j['bones']):
    ref=np.array(r['rotations'][b],dtype=np.float32)
    assert np.allclose(S[:,bi,:],ref), b
print('OK frame-major layout matches core JSON; bones',B,'frames',F)
