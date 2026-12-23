p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\Scripts\RoxyV2Viewer.cs"
s=open(p,encoding="utf-8").read()
old='sb.AppendLine("yaw_delta(Hips)=" + _yawH.ToString("F1") + "   yaw_delta(Foot)=" + _yawF.ToString("F1"));'
new='sb.AppendLine("yaw_delta(Hips)=" + TwistY(_all["Hips"].rotation, _q0[0]).ToString("F1") + "   yaw_delta(Foot)=" + TwistY(_all["Left Foot"].rotation, _q0[1]).ToString("F1"));'
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("HUD reverted to direct twist")
