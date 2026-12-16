using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// НАКЛОН ГОЛОВЫ ЧЕРЕЗ ЕЁ ОРИЕНТАЦИЮ И УШИ.
///
/// Заказчик: «наклон ты по идее в любом случае видишь у головы — проверь.
/// про глаза — в орбите катаются, замерять так себе. уши тоже двигаются».
///
/// Правильный способ: сама КОСТЬ Head имеет ориентацию. Её up/forward
/// дают наклон головы напрямую, независимо от того, куда смотрят глаза
/// и как дёргаются уши (уши — отдельные тела с jiggle, их линия врёт).
///
/// Здесь четыре независимых замера наклона головы, чтобы понять,
/// какой из них честный:
///   1. Head.up          — верх головы (ось «макушка»)
///   2. Head.forward     — куда смотрит лицо (ось «нос»)
///   3. Линия ушей       — Left Ear → Right Ear (для контроля, врёт от jiggle)
///   4. Линия глаз       — Left EyeBall → Right EyeBall (для контроля)
///
/// Плюс: сравнение с позой покоя, чтобы отделить родной наклон модели.
/// </summary>
public static class RoxyHeadTilt
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/head_tilt.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;

    [MenuItem("Roxy/Наклон головы")]
    public static void Run()
    {
        R.Clear();
        Line($"# НАКЛОН ГОЛОВЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        var hd = F("Head");
        Line($"Head найден: {hd != null}");
        if (hd == null) { Finish(); return; }

        var le = F("Left Ear"); var re = F("Right Ear");
        var leb = F("Left EyeBall"); var reb = F("Right EyeBall");
        var lsh = F("Left Shoulder"); var rsh = F("Right Shoulder");
        Line($"Left Ear={le != null} Right Ear={re != null} Left EyeBall={leb != null} Right EyeBall={reb != null}");
        Line("");

        // ---------- ПОКОЙ: родная ориентация ----------
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line("================ ПОКОЙ (родной наклон модели) ================");
        DumpAll(hd, le, re, leb, reb, lsh, rsh);
        Line("");

        // ---------- ПОД СЕТЬЮ ----------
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

        Line("================ ПОД СЕТЬЮ ================");
        DumpAll(hd, le, re, leb, reb, lsh, rsh);
        Line("");

        Line("================ ЧТО ЧЕСТНО ================");
        Line("  уши и глаза — отдельные тела с jiggle, линия между ними врёт;");
        Line("  Head.up и Head.forward — ориентация самой кости, честные.");

        Finish();
    }

    static void DumpAll(Transform hd, Transform le, Transform re, Transform leb, Transform reb,
                        Transform lsh, Transform rsh)
    {
        // 1. Head.up — куда смотрит макушка
        Vector3 up = hd.up;
        float sideFromUp = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        float fwdFromUp = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        Line("  [1] Head.up (макушка):");
        Line($"      up = ({up.x:F3},{up.y:F3},{up.z:F3})  угол от мира {Vector3.Angle(up, Vector3.up):F1}°");
        Line($"      наклон ВБОК = {sideFromUp:+0.0;-0.0}°   наклон ВПЕРЁД = {fwdFromUp:+0.0;-0.0}°");

        // 2. Head.forward — куда смотрит лицо
        Vector3 fw = hd.forward;
        float fwSide = Mathf.Atan2(fw.x, Mathf.Abs(fw.z) + 1e-6f) * Mathf.Rad2Deg;
        float fwPitch = Mathf.Asin(Mathf.Clamp(-fw.y, -1f, 1f)) * Mathf.Rad2Deg;
        Line("  [2] Head.forward (лицо):");
        Line($"      forward = ({fw.x:F3},{fw.y:F3},{fw.z:F3})");
        Line($"      поворот ВБОК = {fwSide:+0.0;-0.0}°   наклон ВПЕРЁД = {fwPitch:+0.0;-0.0}°");

        // 3. Линия ушей
        if (le != null && re != null)
        {
            float dy = (le.position.y - re.position.y) * 100f;
            float dx = (le.position.x - re.position.x) * 100f;
            float slope = Mathf.Atan2(dy, Mathf.Abs(dx) + 1e-6f) * Mathf.Rad2Deg;
            Line("  [3] Линия ушей:");
            Line($"      левое Y={le.position.y:F4} правое Y={re.position.y:F4}");
            Line($"      перекос {dy:+0.00;-0.00} см, ширина {dx:F1} см, наклон {slope:F1}°");
        }
        else Line("  [3] Линия ушей: кости не найдены");

        // 4. Линия глаз
        if (leb != null && reb != null)
        {
            float dy = (leb.position.y - reb.position.y) * 100f;
            float dx = (leb.position.x - reb.position.x) * 100f;
            float slope = Mathf.Atan2(dy, Mathf.Abs(dx) + 1e-6f) * Mathf.Rad2Deg;
            Line("  [4] Линия глаз:");
            Line($"      левый Y={leb.position.y:F4} правый Y={reb.position.y:F4}");
            Line($"      перекос {dy:+0.00;-0.00} см, ширина {dx:F1} см, наклон {slope:F1}°");
        }
        else Line("  [4] Линия глаз: кости не найдены");

        // 5. Плечи — для сравнения
        if (lsh != null && rsh != null)
        {
            float dy = (lsh.position.y - rsh.position.y) * 100f;
            Line("  [5] Линия плеч (для сравнения):");
            Line($"      перекос {dy:+0.00;-0.00} см");
        }

        // 6. Позиция головы
        var pel = rig.pelvis;
        Line("  [6] Позиция головы:");
        Line($"      X={hd.position.x:F4} Y={hd.position.y:F4} Z={hd.position.z:F4}");
        Line($"      от таза: вбок {(hd.position.x - pel.position.x) * 100:+0.0;-0.0} см, " +
             $"вперёд {(hd.position.z - pel.position.z) * 100:+0.0;-0.0} см, " +
             $"вверх {(hd.position.y - pel.position.y) * 100:F1} см");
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