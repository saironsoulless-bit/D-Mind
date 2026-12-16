using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧИСЛОВАЯ ОЦЕНКА ШЕИ: изгиб, поведение под толчком, силуэт.
///
/// Заказчик просил визуальную оценку, но модель не принимает изображения.
/// Поэтому здесь — измеримые суррогаты визуального:
///
///   1. Насколько шея отличается от ПОЗЫ ПОКОЯ модели (её родной изгиб).
///      Если в покое шея уже 12°, то 17° — только +5°, это норма.
///   2. Держится ли шея под толчком (изгиб растёт или нет).
///   3. Смещение головы вбок в см — видно ли невооружённым глазом.
/// </summary>
public static class RoxyNeckNumeric
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/neck_numeric.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;
    static RoxyMuscles mus;
    static RoxyBalance body;
    static RoxySpinalCord cord;

    [MenuItem("Roxy/Числовая оценка шеи")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧИСЛОВАЯ ОЦЕНКА ШЕИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();

        var pel = rig.pelvis;
        var sp = F("Spine"); var ch = F("Chest"); var nk = F("Neck"); var hd = F("Head");
        var lsh = F("Left Shoulder"); var rsh = F("Right Shoulder");

        // ---------- 1. ПОЗА ПОКОЯ (родной изгиб модели) ----------
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line("================ 1. РОДНОЙ ИЗГИБ МОДЕЛИ (поза покоя) ================");
        Line($"{"звено",-16} | {"угол XZ",9} | {"вбок,см",9} | {"вперёд,см",10}");
        Line("-----------------|-----------|----------|-----------");
        float restNeck = Seg("спина→грудь", sp, ch);
        float restChest = Seg("грудь→шея", ch, nk);
        float restHead = Seg("шея→голова", nk, hd);
        float restPelHead = Seg("таз→голова", pel, hd);
        Line("");
        Line($"  РОДНОЙ изгиб шеи (шея→голова): {restHead:F1}°");
        Line("");

        // ---------- 2. ПОСЛЕ 10 с СЕТИ ----------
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

        Line("================ 2. ПОСЛЕ 10 с СЕТИ ================");
        Line($"{"звено",-16} | {"угол XZ",9} | {"вбок,см",9} | {"вперёд,см",10}");
        Line("-----------------|-----------|----------|-----------");
        float nowNeck = Seg("спина→грудь", sp, ch);
        float nowChest = Seg("грудь→шея", ch, nk);
        float nowHead = Seg("шея→голова", nk, hd);
        float nowPelHead = Seg("таз→голова", pel, hd);
        Line("");
        Line($"  ПРИРОСТ относительно покоя:");
        Line($"    спина→грудь: +{nowNeck - restNeck:F1}°");
        Line($"    грудь→шея:   +{nowChest - restChest:F1}°");
        Line($"    шея→голова:  {nowHead - restHead:+0.0;-0.0}°");
        Line("");

        // ---------- 3. ВИДИМОСТЬ: сдвиг головы ----------
        Line("================ 3. ВИДНО ЛИ ГЛАЗОМ ================");
        float headSide = (hd.position.x - pel.position.x) * 100f;
        float headFwd = (hd.position.z - pel.position.z) * 100f;
        float shMid = lsh != null && rsh != null ? (lsh.position.x + rsh.position.x) * 0.5f : pel.position.x;
        float headFromShoulders = (hd.position.x - shMid) * 100f;

        Line($"  голова относительно таза:    вбок {headSide:F1} см, вперёд {headFwd:F1} см");
        Line($"  голова относительно плеч:    вбок {headFromShoulders:F1} см");
        Line($"  высота головы над тазом:     {(hd.position.y - pel.position.y) * 100:F1} см");
        Line("");
        Line("  ПОРОГ ЗАМЕТНОСТИ: голова человека ~18 см в ширину.");
        Line("  Сдвиг 2-3 см глаз замечает, 1 см — почти нет.");
        Line("");

        // ---------- 4. ТОЛЧОК ----------
        Line("================ 4. ДЕРЖИТ ЛИ ШЕЯ ТОЛЧОК ================");
        Line("");
        var crb = ch != null ? ch.GetComponent<Rigidbody>() : null;
        if (crb != null)
        {
            float before = nowHead;
            var rows = new (string label, float neck, float head, float tilt)[0];

            // толчок 120 Н вперёд 0.25 с
            for (int i = 0; i < 15; i++)
            {
                crb.AddForce(Vector3.forward * 120f, ForceMode.Force);
                cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f);
            }
            float midNeck = Seg("грудь→шея", ch, nk);
            float midHead = Seg("шея→голова", nk, hd);
            Line($"  во время толчка 120 Н: грудь→шея {midNeck:F1}°  шея→голова {midHead:F1}°  " +
                 $"(прирост шеи {midHead - before:+0.0;-0.0}°)");

            // восстановление 2 с
            float maxHead = midHead;
            float maxNeck = midNeck;
            for (int i = 0; i < 120; i++)
            {
                cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f);
                maxHead = Mathf.Max(maxHead, Seg("шея→голова", nk, hd));
                maxNeck = Mathf.Max(maxNeck, Seg("грудь→шея", ch, nk));
            }
            float afterNeck = Seg("грудь→шея", ch, nk);
            float afterHead = Seg("шея→голова", nk, hd);
            Line($"  после восстановления 2 с: грудь→шея {afterNeck:F1}°  шея→голова {afterHead:F1}°");
            Line($"  максимум за толчок: шея {maxHead:F1}° (было {before:F1}°), грудь {maxNeck:F1}°");
            Line($"  ОЦЕНКА: {(maxHead - before < 8f ? "ШЕЯ ДЕРЖИТ (изгиб вырос <8°)" : "ШЕЯ СКЛАДЫВАЕТСЯ")}");
        }
        Line("");

        Line("================ 5. ИТОГ ================");
        Line("");
        Line($"  родной изгиб шеи модели:  {restHead:F1}°");
        Line($"  изгиб под сетью:          {nowHead:F1}°");
        Line($"  ПРИРОСТ от сети:          {nowHead - restHead:+0.0;-0.0}°");
        Line($"  сдвиг головы от таза:     {headSide:F1} см");
        Line($"  сумма всех звеньев:       {nowNeck + nowChest + nowHead:F1}°");
        Line("");
        Line("  ЧТО СЧИТАТЬ УРОДСТВОМ:");
        Line("    прирост шеи < 10° при сдвиге головы < 2 см — модель держит, норма");
        Line("    прирост > 15° или сдвиг > 3 см — заметно, надо чинить");

        Finish();
    }

    static float Seg(string label, Transform a, Transform b)
    {
        if (a == null || b == null) return 0f;
        Vector3 v = b.position - a.position;
        float ang = Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;
        Line($"  {label,-15} | {Mathf.Abs(ang),8:F1}° | {v.x * 100,8:F1} | {v.z * 100,9:F1}");
        return Mathf.Abs(ang);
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