using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// RoxyTrack v2 viewer: native localRotation (163 bones) from RefCapture, full model, physics off.
/// Keys: 1..3 clip / A,D orbit / W,S zoom / Space pause / arrows frame / R restart / Q quit
/// Args: -shot <png> -clip <i> -frame <n> [-selftest <dir>]
public class RoxyV2Viewer : MonoBehaviour
{
    static readonly string[] CLIPS = { "R_Walking", "R_Dwarf_Idle", "R_Fast_Run", "LAFAN1_walk1_subject1", "CMU_02_01_walk", "CMU_02_03_run", "LAFAN1_run1_subject2", "Bandai_walk_normal_001", "SOMA_jump_and_land_heavy_001", "100STYLE_Neutral_FW" };
    IntPtr _dummy;
    const string VERSION = "v2_ref_local";

    Transform _master;
    Dictionary<string, Transform> _all;
    string[] _names;
    float[][] _rows;      // per frame: nb*4 (local or world) + 3 root = nb*4+3 floats
    int _nb, _N, _clip = 0, _frame = 0; bool _worldMode = false;
    bool _play = true;
    float _acc = 0f, _az = 30f, _dist = 4.2f;
    Quaternion[] _q0;
    float _yawH, _yawF; Quaternion _prevHq, _prevFq; int _yawFrame = -1;
    Camera _cam;
    string _err = "";
    string _shotPath = ""; int _shotAt = 40; int _tick = 0; bool _selftest = false; string _selftestDir = "";
    string _dumpPath = "";

    void Awake()
    {
        Application.runInBackground = true;
        _master = GameObject.Find("ROXY_MASTER").transform;
        _all = new Dictionary<string, Transform>();
        foreach (var t in _master.GetComponentsInChildren<Transform>(true)) if (!_all.ContainsKey(t.name)) _all[t.name] = t;

        foreach (var mb in _master.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
        foreach (var an in _master.GetComponentsInChildren<Animator>(true)) an.enabled = false;
        Physics.simulationMode = SimulationMode.Script;
        foreach (var rb in _master.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.useGravity = false; }
        foreach (var col in _master.GetComponentsInChildren<Collider>(true)) col.enabled = false;

        var cgo = new GameObject("V2Cam");
        _cam = cgo.AddComponent<Camera>();
        _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f);
        _cam.fieldOfView = 30f; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 100f;
        cgo.AddComponent<AudioListener>();
        var lgo = new GameObject("V2Sun"); var sun = lgo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.25f; sun.color = new Color(1f, 0.97f, 0.93f);
        sun.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.62f);

        int startClip = 0, startFrame = -1;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-clip" && i + 1 < args.Length) int.TryParse(args[i + 1], out startClip);
            if (args[i] == "-frame" && i + 1 < args.Length) int.TryParse(args[i + 1], out startFrame);
            if (args[i] == "-shot" && i + 1 < args.Length) { _shotPath = args[i + 1]; _tick = 0; }
            if (args[i] == "-selftest" && i + 1 < args.Length) { _selftest = true; _selftestDir = args[i + 1]; }
            if (args[i] == "-dump" && i + 1 < args.Length) { _dumpPath = args[i + 1]; }
        }
        Screen.SetResolution(1280, 720, false);
        Load(startClip);
        if (startFrame >= 0 && _N > 0) { _frame = Mathf.Clamp(startFrame, 0, _N - 1); _play = false; }
        if (_dumpPath.Length > 0) Dump();
    }

    void Dump()
    {
        var sb = new StringBuilder();
        sb.AppendLine("clip=" + CLIPS[_clip] + " nb=" + _nb + " N=" + _N + " worldMode=" + _worldMode);
        var seen = new HashSet<string>();
        foreach (var t in _master.GetComponentsInChildren<Transform>(true)) if (!seen.Add(t.name)) sb.AppendLine("DUPNAME " + t.name);
        sb.AppendLine("allCount=" + _all.Count);
        foreach (var n in _names) if (!_all.ContainsKey(n)) sb.AppendLine("MISSING " + n);
        int[] fr = { 0, 5, 15, 30, Mathf.Min(_N - 1, _N / 2) };
        foreach (int f in fr)
        {
            if (f >= _N) continue;
            Apply(f);
            foreach (var n in new[] { "Hips", "Spine", "Left Foot", "Left Arm", "Right Hand" })
            {
                Transform t; if (!_all.TryGetValue(n, out t)) continue;
                sb.AppendLine("f" + f + " " + n + " pos=" + t.position.ToString("F3") + " rot=" + t.rotation.ToString("F3") + " local=" + t.localRotation.ToString("F3") + " lossyScale=" + t.lossyScale.ToString("F2"));
            }
        }
        File.WriteAllText(_dumpPath, sb.ToString());
        Application.Quit();
    }

    void Load(int ci)
    {
        try
        {
            string dir = "D:/Mind/SAIRON/RoxyBase/RoxyTrack/Code/unity/Assets/StreamingAssets/v2";
            if (!File.Exists(dir + "/bones.txt")) dir = Path.Combine(Application.streamingAssetsPath, "v2");
            _names = File.ReadAllLines(dir + (ci >= 3 ? "/lafan1_names.txt" : "/bones.txt"));
            _worldMode = ci >= 3;
            byte[] raw = File.ReadAllBytes(dir + "/" + CLIPS[ci] + ".bin");
            int N = BitConverter.ToInt32(raw, 0); int nb = BitConverter.ToInt32(raw, 4);
            int stride = nb * 4 + 3;
            float[] f = new float[N * stride]; Buffer.BlockCopy(raw, 8, f, 0, N * stride * 4);
            _rows = new float[N][];
            for (int i = 0; i < N; i++) { _rows[i] = new float[stride]; Array.Copy(f, i * stride, _rows[i], 0, stride); }
            _N = N; _nb = nb; _clip = ci; _frame = 0; _acc = 0f; _err = "";
            _q0 = new Quaternion[2];
            Apply(0);
            _q0[0] = _all["Hips"].rotation; _q0[1] = _all["Left Foot"].rotation;
            _yawH = 0f; _yawF = 0f; _prevHq = _q0[0]; _prevFq = _q0[1]; _yawFrame = 0;
        }
        catch (Exception e) { _err = "LOAD FAILED: " + e.Message; }
    }

    void Apply(int fi)
    {
        if (_rows == null) return;
        fi = Mathf.Clamp(fi, 0, _N - 1);
        float[] r = _rows[fi];
        for (int j = 0; j < _nb; j++)
        {
            Transform t;
            if (_all.TryGetValue(_names[j], out t))
            {
                var q = new Quaternion(r[j * 4], r[j * 4 + 1], r[j * 4 + 2], r[j * 4 + 3]);
                if (_worldMode) t.rotation = q; else t.localRotation = q;
            }
        }
        Transform hips; if (_all.TryGetValue("Hips", out hips)) hips.position = new Vector3(r[_nb * 4], r[_nb * 4 + 1], r[_nb * 4 + 2]);
        Physics.SyncTransforms();
    }

    static float TwistY(Quaternion q, Quaternion q0)
    {
        Quaternion d = q * Quaternion.Inverse(q0);
        if (d.w < 0) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
        return 2f * Mathf.Atan2(d.y, d.w) * Mathf.Rad2Deg;
    }

    static float TwistStep(Quaternion qPrev, Quaternion qCur)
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

    void PlaceCamera()
    {
        Vector3 hips = _all["Hips"].position;
        Vector3 target = new Vector3(hips.x, 1.0f, hips.z);
        float az = _az * Mathf.Deg2Rad;
        _cam.transform.position = target + new Vector3(Mathf.Sin(az), 0f, Mathf.Cos(az)) * _dist + new Vector3(0f, 0.35f, 0f);
        _cam.transform.LookAt(target);
    }

    void Update()
    {
        if (Physics.simulationMode != SimulationMode.Script) Physics.simulationMode = SimulationMode.Script;
        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Escape)) { Application.Quit(); return; }
        for (int i = 0; i < CLIPS.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Load(i);
        if (CLIPS.Length > 9 && Input.GetKeyDown(KeyCode.Alpha0)) Load(9);
        if (Input.GetKeyDown(KeyCode.Space)) _play = !_play;
        if (Input.GetKeyDown(KeyCode.R)) { _frame = 0; _acc = 0f; }
        if (Input.GetKeyDown(KeyCode.RightArrow)) { _play = false; _frame = Mathf.Min(_N - 1, _frame + 1); }
        if (Input.GetKeyDown(KeyCode.LeftArrow)) { _play = false; _frame = Mathf.Max(0, _frame - 1); }
        if (Input.GetKey(KeyCode.D)) _az += 70f * Time.deltaTime;
        if (Input.GetKey(KeyCode.A)) _az -= 70f * Time.deltaTime;
        if (Input.GetKey(KeyCode.W)) _dist = Mathf.Max(1.5f, _dist - 2f * Time.deltaTime);
        if (Input.GetKey(KeyCode.S)) _dist = Mathf.Min(12f, _dist + 2f * Time.deltaTime);
        if (_rows == null) return;
        if (_play) { _acc += Time.deltaTime; while (_acc >= 1f / 30f) { _acc -= 1f / 30f; _frame++; if (_frame >= _N) _frame = 0; } }
        Apply(_frame);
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
        PlaceCamera();
        if (_shotPath.Length > 0)
        {
            _tick++;
            if (_tick == _shotAt) ScreenCapture.CaptureScreenshot(_shotPath);
            if (_tick == _shotAt + 25) Application.Quit();
        }
        if (_selftest) { _selftest = false; StartCoroutine(SelfTest()); }
    }

    void OnGUI()
    {
        if (_names == null) { GUI.Label(new Rect(10, 10, 900, 30), "loading... " + _err); return; }
        var sb = new StringBuilder();
        sb.AppendLine("ROXYTRACK V2 viewer   data_version=" + VERSION + (_worldMode ? " (bvh_local)" : " (ref_local163)"));
        sb.AppendLine("clip=" + CLIPS[_clip] + " (" + (_clip + 1) + "/" + CLIPS.Length + ")   frame=" + _frame + "/" + (_N - 1) + (_play ? "  >" : "  ||"));
        sb.AppendLine("yaw_delta(Hips)=" + TwistY(_all["Hips"].rotation, _q0[0]).ToString("F1") + "   yaw_delta(Foot)=" + TwistY(_all["Left Foot"].rotation, _q0[1]).ToString("F1"));
        sb.AppendLine("physics=" + (Physics.simulationMode == SimulationMode.Script ? "OFF" : Physics.simulationMode.ToString()) + "   full model (no hider)");
        sb.AppendLine("[1..9] clip  [Space] pause  [left/right] frame  [A/D] orbit  [W/S] zoom  [Q] quit");
        GUI.Box(new Rect(8, 8, 760, 140), "");
        GUI.Label(new Rect(16, 12, 750, 135), sb.ToString());
    }

    IEnumerator SelfTest()
    {
        Directory.CreateDirectory(_selftestDir);
        string log = "";
        int oldClip = _clip, oldFrame = _frame; bool oldPlay = _play;
        _play = false;
        for (int ci = 0; ci < CLIPS.Length; ci++)
        {
            Load(ci);
            int[] fr = { 0, _N / 2, _N - 1 };
            foreach (int f in fr)
            {
                Apply(f); PlaceCamera();
                var rt = new RenderTexture(420, 560, 24); _cam.targetTexture = rt; _cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(420, 560, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 420, 560), 0, 0); tex.Apply(); RenderTexture.active = null; _cam.targetTexture = null;
                File.WriteAllBytes(Path.Combine(_selftestDir, CLIPS[ci] + "__f" + f + ".png"), tex.EncodeToPNG());
                Destroy(rt); Destroy(tex);
            }
            log += "OK " + CLIPS[ci] + " N=" + _N + "\n";
        }
        File.WriteAllText(Path.Combine(_selftestDir, "selftest_log.txt"), log);
        yield return null;
        Application.Quit();
    }
}
