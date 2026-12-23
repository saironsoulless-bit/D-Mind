p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\Scripts\RoxyV2Viewer.cs"
s=open(p,encoding="utf-8").read()
# state fields
s=s.replace("    Quaternion[] _q0;", "    Quaternion[] _q0;\n    float _yawH, _yawF; Quaternion _prevHq, _prevFq; int _yawFrame = -1;")
# reset in Load after capturing q0
s=s.replace('''            _q0[0] = _all["Hips"].rotation; _q0[1] = _all["Left Foot"].rotation;''',
'''            _q0[0] = _all["Hips"].rotation; _q0[1] = _all["Left Foot"].rotation;
            _yawH = 0f; _yawF = 0f; _prevHq = _q0[0]; _prevFq = _q0[1]; _yawFrame = 0;''')
# accumulate in Update after Apply(_frame)
s=s.replace('''        Apply(_frame); PlaceCamera();''','''        Apply(_frame);
        if (_rows != null)
        {
            if (_frame == 0) { _yawH = 0f; _yawF = 0f; _prevHq = _all["Hips"].rotation; _prevFq = _all["Left Foot"].rotation; _yawFrame = 0; }
            else if (_frame == _yawFrame + 1)
            {
                _yawH += TwistStep(_prevHq, _all["Hips"].rotation);
                _yawF += TwistStep(_prevFq, _all["Left Foot"].rotation);
                _prevHq = _all["Hips"].rotation; _prevFq = _all["Left Foot"].rotation; _yawFrame = _frame;
            }
            else if (_frame != _yawFrame) { RecomputeYaw(); }
        }
        PlaceCamera();''')
# helper functions before PlaceCamera
s=s.replace("    void PlaceCamera()", '''    static float TwistStep(Quaternion qPrev, Quaternion qCur)
    {
        Quaternion d = qCur * Quaternion.Inverse(qPrev);
        if (d.w < 0) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
        return 2f * Mathf.Atan2(d.y, d.w) * Mathf.Rad2Deg;
    }

    void RecomputeYaw()
    {
        int target = _frame; _yawH = 0f; _yawF = 0f;
        Quaternion ph = _q0[0], pf = _q0[1];
        for (int i = 1; i <= target; i++)
        {
            Apply(i); Quaternion h = _all["Hips"].rotation, f = _all["Left Foot"].rotation;
            _yawH += TwistStep(ph, h); _yawF += TwistStep(pf, f); ph = h; pf = f;
        }
        _prevHq = ph; _prevFq = pf; _yawFrame = target; Apply(target);
    }

    void PlaceCamera()''')
# HUD uses accumulated values
s=s.replace('sb.AppendLine("yaw_delta(Hips)=" + TwistY(_all["Hips"].rotation, _q0[0]).ToString("F1") + "   yaw_delta(Foot)=" + TwistY(_all["Left Foot"].rotation, _q0[1]).ToString("F1"));',
            'sb.AppendLine("yaw_delta(Hips)=" + _yawH.ToString("F1") + "   yaw_delta(Foot)=" + _yawF.ToString("F1"));')
open(p,"w",encoding="utf-8").write(s); print("hud unwrap patched")
