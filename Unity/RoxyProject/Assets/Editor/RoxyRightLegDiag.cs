using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА ПРАВОЙ НОГИ: почему доводит только 40% угла.
///
/// ЗАМЕР (шаг 1): при цели +25° левая даёт +14.0°, правая +9.9°.
/// Оси уже одинаковые: обе primary (-1,0,0). Значит причина в другом:
/// масса, привод, коллайдеры или геометрия.
///
/// НИЧЕГО НЕ МЕНЯЕТ на постоянку: отключение коллайдеров и подъём
/// maxForce делаются ВРЕМЕННО внутри замера и откатываются.
/// </summary>
public static class RoxyRightLegDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/right_leg_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 120;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Диагностика правой ноги")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА ПРАВОЙ НОГИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("Ничего не меняется на постоянку.");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        foreach (var d in UnityEngine.Object.FindObjectsByType<RoxyDriver>(FindObjectsSortMode.None))
            d.enabled = false;
        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        var pelvisRb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (pelvisRb != null) pelvisRb.isKinematic = true;

        // ================= ПУНКТ 1: СРАВНЕНИЕ ПАРАМЕТРОВ =================
        Line("================ ПУНКТ 1: СРАВНЕНИЕ ПАРАМЕТРОВ ================");
        Line("");

        var lh = Find("Left leg"); var rh = Find("Right leg");
        var lk = Find("Left Knee"); var rk = Find("Right Knee");
        var lf = Find("Left Foot"); var rf = Find("Right Foot");

        var jlh = lh.GetComponent<ConfigurableJoint>();
        var jrh = rh.GetComponent<ConfigurableJoint>();

        Line($"{"Параметр",-32} | {"Left",12} | {"Right",12} | {"Разница",10} | флаг");
        Line("---------------------------------|--------------|--------------|------------|------");

        Cmp("maxForce привода primary", jlh.slerpDrive.maximumForce, jrh.slerpDrive.maximumForce, "Н");
        Cmp("kp (primary, positionSpring)", jlh.slerpDrive.positionSpring, jrh.slerpDrive.positionSpring, "Н/рад");
        Cmp("kd (primary, positionDamper)", jlh.slerpDrive.positionDamper, jrh.slerpDrive.positionDamper, "Н·с/рад");
        Cmp("Масса Rigidbody бедра", lh.GetComponent<Rigidbody>().mass, rh.GetComponent<Rigidbody>().mass, "кг");
        Cmp("Масса Rigidbody колена", lk.GetComponent<Rigidbody>().mass, rk.GetComponent<Rigidbody>().mass, "кг");
        Cmp("Масса Rigidbody стопы", lf.GetComponent<Rigidbody>().mass, rf.GetComponent<Rigidbody>().mass, "кг");

        // длины
        float lThigh = Vector3.Distance(lh.position, lk.position);
        float rThigh = Vector3.Distance(rh.position, rk.position);
        float lShin = Vector3.Distance(lk.position, lf.position);
        float rShin = Vector3.Distance(rk.position, rf.position);
        Cmp("Длина бедра (таз→колено)", lThigh, rThigh, "м");
        Cmp("Длина голени (колено→стопа)", lShin, rShin, "м");

        Line("");
        Line("=== МИРОВЫЕ ПОЗИЦИИ (симметрия геометрии) ===");
        Line($"{"точка",-16} | {"Left (x,y,z)",-26} | {"Right (x,y,z)",-26} | разница");
        Line("-----------------|----------------------------|----------------------------|--------");
        PosCmp("бедро (hip)", lh.position, rh.position);
        PosCmp("колено (knee)", lk.position, rk.position);
        PosCmp("стопа (foot)", lf.position, rf.position);

        Line("");
        Line("=== ОСИ (должны быть зеркальны или одинаковы) ===");
        Vector3 wlP = lh.TransformDirection(jlh.axis.normalized);
        Vector3 wrP = rh.TransformDirection(jrh.axis.normalized);
        Vector3 wlS = lh.TransformDirection(jlh.secondaryAxis.normalized);
        Vector3 wrS = rh.TransformDirection(jrh.secondaryAxis.normalized);
        Line($"  primary   L=({wlP.x,6:F3},{wlP.y,6:F3},{wlP.z,6:F3})  R=({wrP.x,6:F3},{wrP.y,6:F3},{wrP.z,6:F3})  " +
             $"угол между ними {Vector3.Angle(wlP, wrP):F2}°");
        Line($"  secondary L=({wlS.x,6:F3},{wlS.y,6:F3},{wlS.z,6:F3})  R=({wrS.x,6:F3},{wrS.y,6:F3},{wrS.z,6:F3})  " +
             $"угол между ними {Vector3.Angle(wlS, wrS):F2}°");
        Line($"  local axis L=({jlh.axis.x,6:F3},{jlh.axis.y,6:F3},{jlh.axis.z,6:F3})  " +
             $"R=({jrh.axis.x,6:F3},{jrh.axis.y,6:F3},{jrh.axis.z,6:F3})");
        Line("");

        // ================= БАЗОВЫЙ ЗАМЕР =================
        Line("================ БАЗОВЫЙ ЗАМЕР (до вмешательств) ================");
        float baseL = ProbeAngle(lh, lf, jlh, +25f, out float baseLfwd, out float baseLside);
        float baseR = ProbeAngle(rh, rf, jrh, +25f, out float baseRfwd, out float baseRside);
        Line($"  Left : угол {baseL,6:F1}°  вперёд {baseLfwd,5:F1} см  вбок {baseLside,5:F1} см");
        Line($"  Right: угол {baseR,6:F1}°  вперёд {baseRfwd,5:F1} см  вбок {baseRside,5:F1} см");
        Line("");

        // ================= ПУНКТ 2: КОЛЛАЙДЕРЫ =================
        Line("================ ПУНКТ 2: КОЛЛАЙДЕРЫ ПРАВОЙ НОГИ ================");
        var cols = new List<Collider>();
        foreach (var t in new[] { rh, rk, rf })
            cols.AddRange(t.GetComponents<Collider>());
        // плюс коллайдеры на дочерних (палец)
        var rt = Find("Right Toe");
        if (rt != null) cols.AddRange(rt.GetComponents<Collider>());

        Line($"  коллайдеров на правой ноге: {cols.Count}");
        foreach (var c in cols)
            Line($"    {c.gameObject.name}: {c.GetType().Name}, enabled={c.enabled}");

        // запомнить и отключить
        var wasEnabled = new List<bool>();
        foreach (var c in cols) { wasEnabled.Add(c.enabled); c.enabled = false; }
        Physics.SyncTransforms();

        float noColR = ProbeAngle(rh, rf, jrh, +25f, out float ncFwd, out float ncSide);
        Line("");
        Line($"  С ОТКЛЮЧЁННЫМИ коллайдерами: угол {noColR:F1}°  вперёд {ncFwd:F1} см  вбок {ncSide:F1} см");
        Line($"  БЫЛО: {baseR:F1}°  СТАЛО: {noColR:F1}°  прирост {noColR - baseR:+0.0;-0.0}°");

        bool colCause = (noColR - baseR) > 2f;
        Line($"  ВЕРДИКТ: {(colCause ? "КОЛЛАЙДЕРЫ МЕШАЮТ (прирост >2°)" : "коллайдеры НЕ причина (прирост <=2°)")}");

        // включить обратно
        for (int i = 0; i < cols.Count; i++) cols[i].enabled = wasEnabled[i];
        Physics.SyncTransforms();
        Line("  коллайдеры ВКЛЮЧЕНЫ обратно");
        Line("");

        // ================= ПУНКТ 3: СИЛА =================
        Line("================ ПУНКТ 3: ПОДЪЁМ maxForce ПРАВОГО БЕДРА +50% ================");
        var savedDrive = jrh.slerpDrive;
        float origForce = savedDrive.maximumForce;

        var boosted = savedDrive;
        boosted.maximumForce = origForce * 1.5f;
        jrh.slerpDrive = boosted;
        Physics.SyncTransforms();

        float boostR = ProbeAngle(rh, rf, jrh, +25f, out float bFwd, out float bSide);
        Line($"  maxForce: {origForce:F0} -> {boosted.maximumForce:F0} (+50%)");
        Line($"  угол: {boostR:F1}°  вперёд {bFwd:F1} см  вбок {bSide:F1} см");
        Line($"  БЫЛО: {baseR:F1}°  СТАЛО: {boostR:F1}°  прирост {boostR - baseR:+0.0;-0.0}°");

        bool forceCause = (boostR - baseR) > 3f;
        Line($"  ВЕРДИКТ: {(forceCause ? "СИЛА — ПРИЧИНА (прирост >3°)" : "сила НЕ главная причина (прирост <=3°)")}");

        // откатить
        jrh.slerpDrive = savedDrive;
        Physics.SyncTransforms();
        Line("  maxForce ВОЗВРАЩЁН");
        Line("");

        // ================= ПУНКТ 4: ВЫВОД =================
        Line("================ ПУНКТ 4: ВЫВОД ================");
        Line("");
        Line($"  базовый угол правой:        {baseR:F1}° (левая {baseL:F1}°)");
        Line($"  с отключ. коллайдерами:     {noColR:F1}° (прирост {noColR - baseR:+0.0;-0.0}°)");
        Line($"  с maxForce x1.5:            {boostR:F1}° (прирост {boostR - baseR:+0.0;-0.0}°)");
        Line("");

        if (colCause) Line("  ПРИЧИНА: КОЛЛАЙДЕРЫ правой ноги мешают вращению.");
        else if (forceCause) Line("  ПРИЧИНА: не хватает maxForce привода.");
        else Line("  ПРИЧИНА: НЕ коллайдеры и НЕ maxForce. Смотреть массу/геометрию/kp/kd.");

        Line("");
        Line("  Ничего не изменено. Ждём решения.");

        Finish();
    }

    // ------------------------------------------------------------------
    static void Cmp(string name, float l, float r, string unit)
    {
        float diff = Mathf.Abs(l - r);
        float pct = (Mathf.Abs(l) + Mathf.Abs(r)) > 0.001f
            ? 100f * diff / (Mathf.Max(Mathf.Abs(l), Mathf.Abs(r))) : 0f;
        string flag = pct > 10f ? $"ОТЛИЧИЕ {pct:F0}%" : "ок";
        Line($"{name,-32} | {l,10:F2} {unit,-1} | {r,10:F2} | {pct,9:F1}% | {flag}");
    }

    static void PosCmp(string name, Vector3 l, Vector3 r)
    {
        // зеркалим левую по X и сравниваем с правой
        Vector3 lm = new Vector3(-l.x, l.y, l.z);
        float d = Vector3.Distance(lm, r);
        Line($"{name,-16} | ({l.x,6:F3},{l.y,6:F3},{l.z,6:F3}) | ({r.x,6:F3},{r.y,6:F3},{r.z,6:F3}) | " +
             $"{d * 100,6:F2} см (зеркало)");
    }

    // ------------------------------------------------------------------
    static float ProbeAngle(Transform bone, Transform eff, ConfigurableJoint j,
                            float targetDeg, out float fwdCm, out float sideCm)
    {
        // нейтраль
        mus.RelaxAll();
        j.targetRotation = Quaternion.identity;
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int s = 0; s < SETTLE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        string group = RoxyMuscles.GroupOf(bone.name) ?? "hip";
        var d = j.slerpDrive;
        if (d.positionSpring < 1f)
        {
            d.positionSpring = RoxyMuscles.SpringFor(group);
            d.positionDamper = RoxyMuscles.DamperFor(group);
            d.maximumForce = RoxyMuscles.ForceFor(group);
            j.slerpDrive = d;
        }
        j.rotationDriveMode = RotationDriveMode.Slerp;
        Physics.SyncTransforms();

        Quaternion rest = bone.localRotation;
        Vector3 p0 = eff.position;

        j.targetRotation = Quaternion.AngleAxis(targetDeg, j.axis.normalized);
        Physics.SyncTransforms();
        for (int s = 0; s < DRIVE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Quaternion delta = bone.localRotation * Quaternion.Inverse(rest);
        float a = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), j.axis.normalized),
            delta.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;

        Vector3 dd = eff.position - p0;
        fwdCm = dd.z * 100f;
        sideCm = dd.x * 100f;
        return a;
    }

    static Transform Find(string name)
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