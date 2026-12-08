using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РўР•РЎРў РҐРћР”Р¬Р‘Р«: РёРґС‘С‚ Р»Рё РѕРЅР° Р’РџР•Р РЃР”, РёР»Рё С‚РѕРїС‡РµС‚СЃСЏ РЅР° РјРµСЃС‚Рµ.
///
/// Р—РђР§Р•Рњ: С„РёС‚РЅРµСЃ С…РѕРґСЊР±С‹ = fGait * fUpright, РіРґРµ fGait РјРµСЂСЏРµС‚ РўРћР›Р¬РљРћ
/// СЃРѕРІРїР°РґРµРЅРёРµ СѓРіР»РѕРІ СЃСѓСЃС‚Р°РІРѕРІ СЃ СЌС‚Р°Р»РѕРЅРѕРј. РљСѓРєР»Р° РјРѕР¶РµС‚ СЃРіРёР±Р°С‚СЊ РєРѕР»РµРЅРё
/// РІ С‚Р°РєС‚ РЅР° РјРµСЃС‚Рµ Рё РїРѕР»СѓС‡РёС‚СЊ 0.92, РќР Р РђР—РЈ РЅРµ СЃРґРІРёРЅСѓРІС€РёСЃСЊ РІРїРµСЂС‘Рґ.
/// Р­С‚Рѕ РєР»Р°СЃСЃРёС‡РµСЃРєРёР№ reward hacking, Рё РµРіРѕ РЅР°РґРѕ РїСЂРѕРІРµСЂСЏС‚СЊ РѕС‚РґРµР»СЊРЅС‹Рј Р·Р°РјРµСЂРѕРј.
///
/// РњРµСЂСЏРµРј:
///   1. РЎРњР•Р©Р•РќРР• РўРђР—Рђ Р’РџР•Р РЃР” (z) вЂ” РїСЂРѕС€Р»Р° Р»Рё РѕРЅР° С…РѕС‚СЊ РєР°РєРѕРµ-С‚Рѕ СЂР°СЃСЃС‚РѕСЏРЅРёРµ;
///   2. РЎР”Р’РР“ РЎРўРћРџ вЂ” РїРµСЂРµСЃС‚Р°РІР»СЏР»Р° Р»Рё РЅРѕРіРё;
///   3. Р’Р«РЎРћРўРђ вЂ” РЅРµ СѓРїР°Р»Р° Р»Рё;
///   4. РЎРћР’РџРђР”Р•РќРР• РЎ Р­РўРђР›РћРќРћРњ вЂ” РїРѕРІС‚РѕСЂСЏРµС‚СЃСЏ Р»Рё РїР°С‚С‚РµСЂРЅ.
///
/// РљСЂРёС‚РµСЂРёР№ С…РѕРґСЊР±С‹: СЃРјРµС‰РµРЅРёРµ РІРїРµСЂС‘Рґ > 0.3 Рј Р СЃС‚РѕРїС‹ РїРµСЂРµСЃС‚Р°РІР»СЏР»РёСЃСЊ.
/// </summary>
public static class RoxyWalkTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/walk_test.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    // 10 РЎРЈРЎРўРђР’РћР’: РґРѕР±Р°РІР»РµРЅС‹ РїР»РµС‡Рё РґР»СЏ СЂР°Р±РѕС‚С‹ СЂСѓРє РІ РїСЂРѕС‚РёРІРѕРІРµСЃ РЅРѕРіР°Рј.
    // Р—РђРњР•Р : С‚РµСЃС‚С‹ РїРѕРґР°РІР°Р»Рё 8 СЃСѓСЃС‚Р°РІРѕРІ, Р° С‚СЂРµРЅРµСЂ РѕР±СѓС‡Р°Р» РЅР° 10.
    // РЎРїРёРЅРЅРѕР№ РјРѕР·Рі СЃС‡РёС‚Р°Р» SensorCount=62, С‚РµСЃС‚ РґР°РІР°Р» 58 вЂ” РјРѕР·Рі РЅРµ СЃРѕРІРїР°РґР°Р»
    // РїРѕ СЂР°Р·РјРµСЂРЅРѕСЃС‚Рё, EnsureInit РїРѕРґРјРµРЅСЏР» РµРіРѕ СЃР»СѓС‡Р°Р№РЅС‹Рј, Рё С‚РµСЃС‚ В«РїР°РґР°Р»В».
    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        "Neck", "Head",
    };

    [MenuItem("Roxy/РўРµСЃС‚ С…РѕРґСЊР±С‹")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР•РЎРў РҐРћР”Р¬Р‘Р«  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Р“Р»Р°РІРЅС‹Р№ РІРѕРїСЂРѕСЃ: РёРґС‘С‚ Р’РџР•Р РЃР” РёР»Рё С‚РѕРїС‡РµС‚СЃСЏ РЅР° РјРµСЃС‚Рµ?");
        Line("Р¤РёС‚РЅРµСЃ С…РѕРґСЊР±С‹ РјРµСЂСЏРµС‚ С‚РѕР»СЊРєРѕ СѓРіР»С‹ вЂ” РµРіРѕ РјРѕР¶РЅРѕ РѕР±РјР°РЅСѓС‚СЊ,");
        Line("СЃРіРёР±Р°СЏ РєРѕР»РµРЅРё РІ С‚Р°РєС‚ Рё РЅРµ РґРІРёРіР°СЏСЃСЊ. РџСЂРѕРІРµСЂСЏРµРј СЃРјРµС‰РµРЅРёРµ.");
        Line("");

        Compare("СЂР°Р±РѕС‡РёР№ (СЃС‚РѕР№РєР°)", "C:/SAIRON/Roxy/Brain/roxy_58phase.json");
        Compare("РѕР±СѓС‡РµРЅРЅС‹Р№ (С…РѕРґСЊР±Р°)", "C:/SAIRON/Roxy/Brain/roxy_trained.json");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Compare(string label, string brainPath)
    {
        Line($"=== {label} ===");

        // РџР РћР“Р Р•Р’ РџР РћР¦Р•РЎРЎРђ вЂ” РћР‘РЇР—РђРўР•Р›Р•Рќ Р’ BATCHMODE.
        //
        // Р—РђРњР•Р : РїРµСЂРІС‹Р№ OpenScene РІ batchmode РќР• Р°РєС‚РёРІРёСЂСѓРµС‚ СЃС†РµРЅСѓ РїРѕР»РЅРѕСЃС‚СЊСЋ вЂ”
        // РєРѕРјРїРѕРЅРµРЅС‚С‹ РЅРµ РїРѕР»СѓС‡Р°СЋС‚ Awake, С„РёР·РёРєР° РЅРµ РёРЅРёС†РёР°Р»РёР·РёСЂРѕРІР°РЅР°.
        // Р РµР·СѓР»СЊС‚Р°С‚: РїРµСЂРІС‹Р№ РїСЂРѕРіРѕРЅ 17%, РІС‚РѕСЂРѕР№ Рё С‚СЂРµС‚РёР№ вЂ” 99%. РўРѕС‚ Р¶Рµ РјРѕР·Рі,
        // С‚Р° Р¶Рµ РїРѕР·Р°, С‚Р° Р¶Рµ СЃС†РµРЅР°. Р­С‚Рѕ СЃС‚РѕРёР»Рѕ РЅРµСЃРєРѕР»СЊРєРёС… С‡Р°СЃРѕРІ РїРѕРёСЃРєР°
        // РЅРµСЃСѓС‰РµСЃС‚РІСѓСЋС‰РёС… РѕС€РёР±РѕРє РІ РјРѕР·РіРµ Рё РѕР±СѓС‡РµРЅРёРё.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("  ROXY_MASTER РЅРµ РЅР°Р№РґРµРЅ"); return; }

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = brainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  РјРѕР·Рі РЅРµ РїРѕРґРѕС€С‘Р»: nIn={(cord.brain != null ? cord.brain.nIn : -1)}, " +
                 $"СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}");
            Line("");
            return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();             // РїСЂРёРјРµРЅРёС‚СЊ С€РёСЂРёРЅСѓ СЃС‚РѕР№РєРё
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        float h0 = rig.pelvis.position.y;
        Vector3 hip0 = rig.pelvis.position;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        Vector3 lf0 = lf.position, rf0 = rf.position;

        // СЌС‚Р°Р»РѕРЅ РґР»СЏ СЃСЂР°РІРЅРµРЅРёСЏ РїР°С‚С‚РµСЂРЅР°
        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        var restRot = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var mn in MotorJoints)
        {
            var mt = Find(root, mn);
            if (mt != null) restRot[mn] = mt.localRotation;
        }

        float minH = h0;
        float footTravelL = 0f, footTravelR = 0f;
        float gaitErr = 0f; int gaitN = 0;
        float phase = 0f;
        Vector3 lastL = lf0, lastR = rf0;

        for (int i = 0; i < 600; i++)   // 10 СЃРµРєСѓРЅРґ
        {
            phase += 1f / 60f;
            if (cord != null && gait != null)
                cord.gaitPhase = Mathf.Repeat(phase / Mathf.Max(0.01f, gait.Duration), 1f);

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            footTravelL += (lf.position - lastL).magnitude;
            footTravelR += (rf.position - lastR).magnitude;
            lastL = lf.position; lastR = rf.position;

            // СЃРѕРІРїР°РґРµРЅРёРµ СЃ СЌС‚Р°Р»РѕРЅРѕРј
            if (gait != null && i > 10)
            {
                gait.Sample(phase, out var gAng);
                for (int gi = 0; gi < MotorJoints.Length; gi++)
                {
                    int col = gait.IndexOf(MotorJoints[gi]);
                    if (col < 0) continue;
                    var jt = Find(root, MotorJoints[gi]);
                    if (jt == null) continue;
                    var jj = jt.GetComponent<ConfigurableJoint>();
                    if (jj == null || !restRot.TryGetValue(MotorJoints[gi], out var rq)) continue;

                    Quaternion delta = jt.localRotation * Quaternion.Inverse(rq);
                    Vector3 ax = jj.axis.normalized;
                    float a = 2f * Mathf.Atan2(
                        Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w);
                    float act = a * Mathf.Rad2Deg;

                    gaitErr += Mathf.Min(1f, Mathf.Abs(act - gAng[col]) / 90f);
                    gaitN++;
                }
            }
        }

        Vector3 hipEnd = rig.pelvis.position;
        float forward = Vector3.Dot(hipEnd - hip0, Vector3.forward);
        float lateral = Vector3.Dot(hipEnd - hip0, Vector3.right);
        float minPct = 100f * minH / h0;
        float match = gaitN > 0 ? 1f - gaitErr / gaitN : 0f;

        Line($"  СЃРјРµС‰РµРЅРёРµ С‚Р°Р·Р° Р’РџР•Р РЃР”: {forward * 100:F1} СЃРј");
        Line($"  СЃРјРµС‰РµРЅРёРµ С‚Р°Р·Р° РІР±РѕРє:   {lateral * 100:F1} СЃРј");
        Line($"  СЃСѓРјРјР°СЂРЅС‹Р№ РїСѓС‚СЊ СЃС‚РѕРї:  L {footTravelL * 100:F0} СЃРј, R {footTravelR * 100:F0} СЃРј");
        Line($"  РјРёРЅРёРјР°Р»СЊРЅР°СЏ РІС‹СЃРѕС‚Р°:   {minPct:F0}%");
        Line($"  СЃРѕРІРїР°РґРµРЅРёРµ СЃ СЌС‚Р°Р»РѕРЅРѕРј: {match:F2}");
        Line("");
        Line($"  РР”РЃРў Р’РџР•Р РЃР”: {(forward > 0.3f ? "Р”Рђ" : "РќР•Рў (С‚РѕРїС‡РµС‚СЃСЏ РЅР° РјРµСЃС‚Рµ)")}");
        Line($"  РџР•Р Р•РЎРўРђР’Р›РЇР•Рў РќРћР“Р: {(footTravelL > 0.3f && footTravelR > 0.3f ? "Р”Рђ" : "РќР•Рў")}");
        Line($"  РќР• РЈРџРђР›Рђ: {(minPct > 70f ? "Р”Рђ" : "РќР•Рў")}");
        Line("");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}