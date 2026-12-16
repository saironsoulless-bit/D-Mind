using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЛНЫЙ ЗАМЕР ОСАНКИ С РАЗНЫХ РАКУРСОВ.
///
/// Заказчик: «меряй по-разному: спереди, сбоку, смотри высоту плеч».
///
/// Здесь два независимых вида оценки:
///
///   ФРОНТ (спереди — симметрия):
///     • высота плеч слева/справа: перекос в см
///     • наклон линии плеч (градусы)
///     • сдвиг головы от оси симметрии
///     • сдвиг таза от оси симметрии
///     • разница веса на ногах
///
///   ПРОФИЛЬ (сбоку — прогиб):
///     • угол спины, груди, шеи от вертикали
///     • прогиб назад/вперёд (лордоз/кифоз): где торс выпирает
///     • положение головы относительно линии таз→стопы
///
///   ЧИСЛЕННО:
///     • сумма углов звеньев
///     • зигзаг (смена знака)
///
/// Рендеры во фронт/профиль сохраняются в Docs/posture/.
/// </summary>
public static class RoxyPostureFull
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/posture_full.log";
    const string OutDir = "C:/SAIRON/Roxy/Docs/posture";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;

    [MenuItem("Roxy/Полный замер осанки")]
    public static void Run()
    {
        R.Clear();
        Directory.CreateDirectory(OutDir);
        Line($"# ПОЛНЫЙ ЗАМЕР ОСАНКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        for (int i = 0; i < 600; i++) { cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f); }

        var pel = rig.pelvis;
        var sp = F("Spine"); var ch = F("Chest"); var nk = F("Neck"); var hd = F("Head");
        var lsh = F("Left Shoulder"); var rsh = F("Right Shoulder");
        var lf = F("Left Foot"); var rf = F("Right Foot");
        var la = F("Left Arm"); var ra = F("Right Arm");

        // ================= ФРОНТ =================
        Line("================ ФРОНТ (симметрия) ================");
        Line("");
        if (lsh != null && rsh != null)
        {
            float dy = (lsh.position.y - rsh.position.y) * 100f;
            float dx = (lsh.position.x - rsh.position.x) * 100f;
            float slope = Mathf.Atan2(Mathf.Abs(dy), Mathf.Abs(dx) + 1e-6f) * Mathf.Rad2Deg;
            Line($"  ВЫСОТА ПЛЕЧ:");
            Line($"    левое  Y = {lsh.position.y:F4}");
            Line($"    правое Y = {rsh.position.y:F4}");
            Line($"    ПЕРЕКОС = {dy:+0.00;-0.00} см   (порог <1.5)");
            Line($"    ширина плеч = {dx:F1} см");
            Line($"    наклон линии плеч = {slope:F1}°");
        }
        Line("");
        if (hd != null)
        {
            Line($"  ГОЛОВА:");
            Line($"    X = {hd.position.x:F4}  (сдвиг от таза {((hd.position.x - pel.position.x) * 100):+0.0;-0.0} см)");
            if (lsh != null && rsh != null)
            {
                float mid = (lsh.position.x + rsh.position.x) * 0.5f;
                Line($"    сдвиг от центра плеч = {((hd.position.x - mid) * 100):+0.0;-0.0} см");
            }
        }
        Line("");
        Line($"  ТАЗ:  X = {pel.position.x:F4}");
        if (lf != null && rf != null)
        {
            float footMid = (lf.position.x + rf.position.x) * 0.5f;
            Line($"    центр стоп X = {footMid:F4}   сдвиг таза от стоп = {((pel.position.x - footMid) * 100):+0.0;-0.0} см");
            Line($"    ширина стойки = {((rf.position.x - lf.position.x) * 100):F1} см");
        }
        Line("");
        skin.Sense();
        float wl = skin.weightLeft, wr = skin.weightRight;
        float ws = wl + wr;
        if (ws > 1f) Line($"  ВЕС: левая {100f * wl / ws:F1}%  правая {100f * wr / ws:F1}%  перекос {Mathf.Abs(100f * wl / ws - 50f):F1}%");
        Line("");

        // ================= ПРОФИЛЬ =================
        Line("================ ПРОФИЛЬ (прогиб) ================");
        Line("");
        Line($"{"звено",-16} | {"вбок X",8} | {"вперёд Z",9} | {"угол XZ",8}");
        Line("-----------------|----------|-----------|---------");

        float Ang(Transform a, Transform b)
        {
            if (a == null || b == null) return 0f;
            Vector3 v = b.position - a.position;
            return Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;
        }
        float AngZ(Transform a, Transform b)
        {
            if (a == null || b == null) return 0f;
            Vector3 v = b.position - a.position;
            return Mathf.Atan2(v.z, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;
        }

        void Row(string label, Transform a, Transform b)
        {
            if (a == null || b == null) return;
            Vector3 v = b.position - a.position;
            float ax = Mathf.Abs(Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg);
            float az = Mathf.Abs(Mathf.Atan2(v.z, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg);
            Line($"  {label,-15} | {v.x * 100,7:F1} | {v.z * 100,8:F1} | {(ax + az),7:F1}°");
        }

        Row("таз→спина", pel, sp);
        Row("спина→грудь", sp, ch);
        Row("грудь→шея", ch, nk);
        Row("шея→голова", nk, hd);
        Row("таз→голова", pel, hd);
        Line("");
        Line($"  ПРОГИБ ВПЕРЁД (Z, таз→голова): {((hd.position.z - pel.position.z) * 100):+0.0;-0.0} см");
        Line($"  ПРОГИБ ВБОК (X, таз→голова):   {((hd.position.x - pel.position.x) * 100):+0.0;-0.0} см");
        Line("");

        // ================= ЧИСЛЕННО =================
        Line("================ ЧИСЛЕННО ================");
        Line("");
        float a1 = Mathf.Abs(Ang(sp, ch)), a2 = Mathf.Abs(Ang(ch, nk)), a3 = Mathf.Abs(Ang(nk, hd));
        float z1 = Mathf.Abs(AngZ(sp, ch)), z2 = Mathf.Abs(AngZ(ch, nk)), z3 = Mathf.Abs(AngZ(nk, hd));
        float sumX = a1 + a2 + a3;
        float sumZ = z1 + z2 + z3;
        float sum = sumX + sumZ;
        Line($"  СУММА |углов| звеньев: {sum:F1}°   (порог <15)");
        Line($"    вбок: {sumX:F1}°   вперёд: {sumZ:F1}°");
        Line("");
        int s1 = Mathf.Abs(a1) < 2f ? 0 : System.Math.Sign(Ang(sp, ch));
        int s2 = Mathf.Abs(a2) < 2f ? 0 : System.Math.Sign(Ang(ch, nk));
        int s3 = Mathf.Abs(a3) < 2f ? 0 : System.Math.Sign(Ang(nk, hd));
        int zig = Mathf.Abs(s1 - s2) + Mathf.Abs(s2 - s3);
        Line($"  ЗИГЗАГ: {zig}   (0 = все звенья в одну сторону)");
        Line($"    спина {a1:F1}°  грудь {a2:F1}°  шея {a3:F1}°");
        Line("");

        // ================= РЕНДЕРЫ =================
        Line("================ РЕНДЕРЫ ================");
        var camGo = new GameObject("PCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        cam.fieldOfView = 34f;
        cam.nearClipPlane = 0.05f;
        var lg = new GameObject("PLight");
        var li = lg.AddComponent<Light>();
        li.type = LightType.Directional; li.intensity = 1.4f;
        lg.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
        var lg2 = new GameObject("PFill");
        var li2 = lg2.AddComponent<Light>();
        li2.type = LightType.Directional; li2.intensity = 0.6f;
        lg2.transform.rotation = Quaternion.Euler(15f, -140f, 0f);

        Vector3 focus = ch != null ? (ch.position + hd.position) * 0.5f : pel.position + Vector3.up;
        Shot(cam, focus, new Vector3(0f, 0f, -2.4f), "01_front");
        Shot(cam, focus, new Vector3(2.4f, 0f, 0f), "02_side");
        Shot(cam, focus, new Vector3(0f, 0f, 2.4f), "03_back");
        Shot(cam, focus, new Vector3(1.7f, 0f, -1.7f), "04_three_quarter");
        Vector3 nf = ch != null && hd != null ? (ch.position + hd.position) * 0.5f : focus;
        Shot(cam, nf, new Vector3(0.9f, 0f, 0f), "05_side_closeup", 0.45f);
        Shot(cam, nf, new Vector3(0f, 0f, -0.9f), "06_front_closeup", 0.45f);

        Line("");
        Line("================ ИТОГ ================");
        Line($"  перекос плеч:   {(lsh != null && rsh != null ? Mathf.Abs((lsh.position.y - rsh.position.y) * 100) : 0f):F2} см  (порог <1.5)");
        Line($"  сдвиг головы:   {Mathf.Abs((hd.position.x - pel.position.x) * 100):F2} см  (порог <1.5)");
        Line($"  сумма углов:    {sum:F1}°  (порог <15)");
        Line($"  зигзаг:         {zig}  (порог 0)");
        Line($"  высота таза:    {(pel.position.y / 0.862f * 100):F0}%  (порог >95)");
        Line($"  ЦМ:             {body.comError * 100:F1} см  (порог <4)");

        Finish();
    }

    static void Shot(Camera cam, Vector3 focus, Vector3 offset, string name, float dist = 1f)
    {
        cam.transform.position = focus + offset.normalized * (offset.magnitude * dist);
        cam.transform.LookAt(focus);
        const int W = 900, H = 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null;
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        Line($"  {name}.png");
    }

    static Transform F(string name)
    {
        foreach (var b in rig.bones) if (b != null && b.name == name) return b;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}