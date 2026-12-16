using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ПРОИСХОДИТ С КОЛЕНОМ ВО ВРЕМЯ ПРОСЕДАНИЯ.
///
/// ЗАМЕР: даже при силе колена 450 Н·м и поясе 0.5 веса тело медленно
/// опускается к 0.55 м (наклон всего 10°). Нужно понять: привод вообще
/// включён? Дошёл ли он до предела? Или сустав просто «не доезжает» до цели
/// из-за лимита/оси/демпфера?
///
/// Печатаем каждые 0.3 с: угол от цели, момент привода, его предел,
/// spring, damper, и фактический угол сгиба колена (по костям).
/// </summary>
public static class RoxyKneeSagProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\knee_sag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[SAG] " + s); }

    [MenuItem("Roxy/Колено: что происходит при проседании")]
    public static void Run()
    {
        R.Clear();
        L($"# КОЛЕНО ВО ВРЕМЯ ПРОСЕДАНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        mus.StanceAbduction = 0f;   // отведение убрано (замер knee_sag: давало «шпагат»)

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        for (int k = 0; k < 6; k++)
        {
            float side = 0f;
            float fwd = k >= 4 ? 4f : (k <= 1 ? 2f : 6f);
            mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], fwd, side);
        }
        Physics.SyncTransforms();

        var lFoot0 = Find(root, "Left Foot");
        var rFoot0 = Find(root, "Right Foot");
        var lHip0 = Find(root, "Left leg");
        var rHip0 = Find(root, "Right leg");
        var lk = Find(root, "Left Knee");
        var lf = Find(root, "Left Foot");
        var lh = Find(root, "Left leg");
        var hips = Find(root, "Hips");
        var jL = lk != null ? lk.GetComponent<ConfigurableJoint>() : null;

        L($"колено: spring={(jL != null ? jL.slerpDrive.positionSpring : 0):F0} " +
          $"damper={(jL != null ? jL.slerpDrive.positionDamper : 0):F0} " +
          $"maxForce={(jL != null ? jL.slerpDrive.maximumForce : 0):F0}");
        L($"ступени: бедро {mus.GetType().Name} → таблица hip={RoxyMuscles.ForceFor("hip")} " +
          $"knee={RoxyMuscles.ForceFor("knee")} ankle={RoxyMuscles.ForceFor("ankle")}");

        // ГИПОТЕЗА: тело оседает не из-за силы, а потому что колено НЕ ЗАМКНУТО.
        // У человека в стойке колено разогнуто до упора (0°) и держится связками,
        // а не мышцами. Проверим: ставим колену цель 0° и увеличиваем жёсткость,
        // не трогая силу (maxForce).
        L("");
        L("--- ЛОДЫЖКА И БЕДРО: spring x1/3/6, колено на 0 ---");
        foreach (float mult in new[] { 1f, 3f, 6f })
        {
            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms();
            bal.SetStanceWidth(0.25f);
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            foreach (var m in mus.All)
            {
                if (m.group != "ankle" && m.group != "hip") continue;
                var j = m.joint; if (j == null) continue;
                var d = j.slerpDrive; d.positionSpring *= mult; j.slerpDrive = d;
            }
            for (int k = 0; k < 6; k++)
            {
                float side = k == 0 ? mus.StanceAbduction : (k == 1 ? -mus.StanceAbduction : 0f);   // = 0
                mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], 0f, side);
            }
            Physics.SyncTransforms();
            float y0b = hips != null ? hips.position.y : 0f, hmin = y0b, maxTilt = 0f, tt = 0f;
            for (int i = 0; i < 300; i++)
            {
                Physics.Simulate(1f / 60f); Physics.SyncTransforms(); tt += 1f / 60f;
                float hy = hips != null ? hips.position.y : 0f;
                hmin = Mathf.Min(hmin, hy);
                var chestT = Find(root, "Chest");
                if (hips != null && chestT != null)
                {
                    Vector3 up = (chestT.position - hips.position).normalized;
                    float tilt2 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                    if (tilt2 > maxTilt) maxTilt = tilt2;
                }
                if (hy < y0b - 0.25f || maxTilt > 40f) break;
            }
            L($"  spring x{mult:F0}: таз min {hmin:F3}, наклон {maxTilt:F1}°, время {tt:F2} с");
        }
        L("");
        L($"{"t",5} | {"таз Y",6} | {"сгиб колена",11} | {"момент, Н·м",11} | {"предел",7} | {"насыщ.",6} | {"от цели, °",10}");
        L(new string('-', 74));

        float y0 = hips != null ? hips.position.y : 0f;
        for (int i = 0; i <= 240; i++)
        {
            if (i % 18 == 0)
            {
                // РАЗЪЕЗЖАЮТСЯ ЛИ НОГИ В СТОРОНЫ: расстояние между стопами
                // и угол отведения бедра. Если колени прямые (сгиб ~175-180°),
                // а таз падает — значит ноги расходятся в шпагат, а не сгибаются.
                float sep = (lFoot0 != null && rFoot0 != null)
                    ? Vector3.Distance(lFoot0.position, rFoot0.position) : 0f;
                float abd = 0f;
                if (lh != null && lk != null)
                {
                    Vector3 vH = lk.position - lh.position;
                    abd = Mathf.Atan2(vH.x, Mathf.Abs(vH.y) + 1e-6f) * Mathf.Rad2Deg;
                }
                L($"   [сепарация стоп {sep:F3} м, отведение бедра {abd:F1}°]");
            }
            if (i % 18 == 0 && lk != null)
            {
                float flex = Vector3.Angle(lh.position - lk.position, lf.position - lk.position);
                float torque = jL != null ? jL.currentTorque.magnitude : 0f;
                float cap = jL != null ? jL.slerpDrive.maximumForce : 1f;
                float err = jL != null ? Quaternion.Angle(jL.targetRotation, lk.localRotation) : 0f;
                L($"{i * 1f / 60f,5:F1} | {(hips != null ? hips.position.y - y0 : 0f),6:F3} | " +
                  $"{flex,11:F1} | {torque,11:F1} | {cap,7:F0} | {torque / Mathf.Max(1f, cap),6:F2} | {err,10:F1}");
            }

            // как агент: поза + тонус
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            for (int k = 0; k < 6; k++)
            {
                float side = k == 0 ? mus.StanceAbduction : (k == 1 ? -mus.StanceAbduction : 0f);   // = 0
                float fwd = k >= 4 ? 4f : (k <= 1 ? 2f : 6f);
                mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], fwd, side);
            }

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        L("");
        L("Если насыщение < 1, а тело проседает — привод НЕ упирается в предел:");
        L("тогда дело в цели/демпфере или в том, что едет другой сустав.");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}