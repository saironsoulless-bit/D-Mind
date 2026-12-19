using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// ШАГ 0: ЧИСТЫЙ РЕФЕРЕНС В ПЛЕЕРЕ (без политики, без физики).
/// Проигрывает эталонные клипы прямо на костях клона:
///   IDLE  — RoxyIdleClip (13 суставов, 8 с), ноги в покое;
///   WALK  — RoxyWalkClip (13) + RoxyWalkLegsClip (8), 1 с, цикл.
/// Клавиши: 1 — IDLE, 2 — WALK, R — рестарт, H — панель.
/// В лог пишется наклон корпуса и смещение таза по кадрам — проверка «референс чистый».
/// </summary>
public class RoxyRefClipViewer : MonoBehaviour
{
    public Transform rigRoot;
    public int mode = 0;            // 0 = IDLE, 1 = WALK
    public string logPath = @"C:\SAIRON\RoxyBase\Docs\ref_clip_viewer.log";

    static readonly string[] J13 = { "Hips", "Spine", "Chest", "Neck", "Head",
        "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm",
        "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };
    static readonly string[] JLegs = { "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Left Toe", "Right Toe" };

    Transform[] _b13 = new Transform[13];
    Transform[] _bLegs = new Transform[8];
    float _t; float _logT; readonly StringBuilder _sb = new StringBuilder();
    float _tiltMin = 999f, _tiltMax = -999f, _hipMin = 999f, _hipMax = -999f, _tiltSum = 0f; int _n;

    void Start()
    {
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        if (rigRoot == null) rigRoot = transform;
        for (int i = 0; i < 13; i++) _b13[i] = Find(rigRoot, J13[i]);
        for (int i = 0; i < 8; i++) _bLegs[i] = Find(rigRoot, JLegs[i]);
        _sb.AppendLine("# t_s mode tiltDeg hipsY hipsX hipsZ");
        // CLI: -mode 0|1 (0=IDLE, 1=WALK) — для headless-проверки
        var av = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < av.Length - 1; i++) if (av[i] == "-mode") int.TryParse(av[i + 1], out mode);
        Debug.Log("[REFVIEW] старт, mode=" + mode + " (0=IDLE, 1=WALK)");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) { mode = 0; _t = 0f; }
        if (Input.GetKeyDown(KeyCode.Alpha2)) { mode = 1; _t = 0f; }
        if (Input.GetKeyDown(KeyCode.R)) { _t = 0f; }

        _t += Time.deltaTime;
        Apply(_t);

        _logT += Time.deltaTime;
        if (_logT >= 0.1f)
        {
            _logT = 0f;
            var hips = _b13[0]; var chest = _b13[2];
            float tilt = 0f, hy = 0f, hx = 0f, hz = 0f;
            if (hips != null && chest != null)
            {
                Vector3 up = (chest.position - hips.position).normalized;
                tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                hy = hips.position.y; hx = hips.position.x; hz = hips.position.z;
            }
            if (tilt < _tiltMin) _tiltMin = tilt;
            if (tilt > _tiltMax) _tiltMax = tilt;
            _tiltSum += tilt; _n++;
            _sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F2} {1} {2:F2} {3:F3} {4:F3} {5:F3}",
                _t, mode == 0 ? "IDLE" : "WALK", tilt, hy, hx, hz));
            try { File.WriteAllText(logPath,
                "# t_s mode tiltDeg hipsY hipsX hipsZ\n" +
                $"# tilt: min={_tiltMin:F2} max={_tiltMax:F2} mean={_tiltSum / Mathf.Max(1, _n):F2} (град)\n" + _sb); }
            catch { }
        }
    }

    void Apply(float t)
    {
        if (mode == 0)
        {
            int n = RoxyIdleClip.Frames - 1;
            int f = ((int)(t * RoxyIdleClip.Fps)) % n;
            var fr = RoxyIdleClip.Frame(f);
            for (int i = 0; i < 13; i++)
                if (_b13[i] != null) _b13[i].localRotation = Q(fr[i]);
        }
        else
        {
            int n = RoxyWalkClip.Frames - 1;
            int f = ((int)(t * RoxyWalkClip.Fps)) % n;
            var fr = RoxyWalkClip.Frame(f);
            for (int i = 0; i < 13; i++)
                if (_b13[i] != null) _b13[i].localRotation = Q(fr[i]);
            int nl = RoxyWalkLegsClip.Frames - 1;
            int fl = ((int)(t * RoxyWalkLegsClip.Fps)) % nl;
            var lfr = RoxyWalkLegsClip.Frame(fl);
            for (int i = 0; i < 8; i++)
                if (_bLegs[i] != null) _bLegs[i].localRotation = Q(lfr[i]);
        }
    }

    static Quaternion Q(float[] deg)
    {
        return Quaternion.Euler(deg[0] * Mathf.Rad2Deg, deg[1] * Mathf.Rad2Deg, deg[2] * Mathf.Rad2Deg);
    }

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(12, 12, 520, 70),
            $"REF {(mode == 0 ? "IDLE (8 c)" : "WALK (1 c)")}  t={_t:F2}\n" +
            "1 — IDLE, 2 — WALK, R — рестарт, H — панель");
    }

    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
