using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р—РђРњР•Р  РќРђРљР›РћРќРђ РЎРџРРќР«: РЅР°СЃРєРѕР»СЊРєРѕ РѕРЅР° СЂРµР°Р»СЊРЅРѕ СЃРѕРіРЅСѓС‚Р° РїСЂРё СЃС‚РѕР№РєРµ.
///
/// Р—РђРљРђР—Р§РРљ (СЃРєСЂРёРЅС€РѕС‚): В«Spine 24.1В°В» Рё В«РЅРµ РІС‹РіР»СЏРґРёС‚ РєР°Рє СѓРїСЂР°РІР»СЏРµРјР°СЏ СЃРїРёРЅР°В».
/// РџСЂРµРґРµР» Spine РІ СЃС†РµРЅРµ В±10В°, Р·РЅР°С‡РёС‚ 24.1В° вЂ” СЌС‚Рѕ РџР РћР‘РћР™ РІ 2.4 СЂР°Р·Р°.
///
/// Р—РґРµСЃСЊ РјРµСЂСЏРµРј РЅРµ С†РµР»СЊ СЃРµС‚Рё, Р° Р¤РђРљРў: СѓРіРѕР» РјРµР¶РґСѓ РІРµРєС‚РѕСЂРѕРј С‚Р°Р·в†’РіСЂСѓРґСЊ
/// Рё РІРµСЂС‚РёРєР°Р»СЊСЋ, Рё РѕС‚РґРµР»СЊРЅРѕ РІРєР»Р°Рґ РєР°Р¶РґРѕРіРѕ СЃСѓСЃС‚Р°РІР° С‚РѕСЂСЃР°.
/// </summary>
public static class RoxySpineAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/spine_audit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("Roxy/РђСѓРґРёС‚ СЃРїРёРЅС‹")]
    public static void Run()
    {
        R.Clear();
        Line($"# РђРЈР”РРў РЎРџРРќР«  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // РїСЂРѕРіСЂРµРІ
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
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
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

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
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        // РїРѕР·Р° РїРѕРєРѕСЏ
        var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
        var limits = new System.Collections.Generic.Dictionary<string, (float lo, float hi)>();
        foreach (var mn in MotorJoints)
        {
            var t = Find(root, mn);
            if (t == null) continue;
            rest[mn] = t.localRotation;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j != null) limits[mn] = (j.lowAngularXLimit.limit, j.highAngularXLimit.limit);
        }

        Line($"{"t",3} | {"С‚Р°Р·%",5} | {"РЅР°РєР»РѕРЅ С‚Р°Р·в†’РіСЂСѓРґСЊ",16} | {"Spine",6} | {"Chest",6} | {"Neck",6} | {"РіРѕР»РѕРІР° РѕС‚ РІРµСЂС‚.",16}");
        Line("----|-------|------------------|--------|--------|--------|----------------");

        float worstSpine = 0f, worstChest = 0f;
        for (int i = 0; i < 900; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i % 60 == 0)
            {
                var pv = rig.pelvis;
                var ch = Find(root, "Chest");
                Vector3 up = ch.position - pv.position;
                float tilt = Vector3.Angle(up, Vector3.up);

                float sp = SignedDeg(root, "Spine", rest);
                float cp = SignedDeg(root, "Chest", rest);
                float nk = SignedDeg(root, "Neck", rest);
                worstSpine = Mathf.Max(worstSpine, Mathf.Abs(sp));
                worstChest = Mathf.Max(worstChest, Mathf.Abs(cp));

                // РЈР“РћР› Р“РћР›РћР’Р« РћРў Р’Р•Р РўРРљРђР›Р вЂ” С‚Рѕ, С‡С‚Рѕ Р·Р°РєР°Р·С‡РёРє РІРёРґРёС‚ РєР°Рє
                // В«РіРѕР»РѕРІР° РІРёСЃРёС‚В». РњРµСЂСЏРµРј РІРµРєС‚РѕСЂ РѕС‚ С€РµРё Рє РіРѕР»РѕРІРµ.
                var hd = Find(root, "Head");
                var nkT = Find(root, "Neck");
                float headTilt = 0f;
                if (hd != null && nkT != null)
                {
                    Vector3 hv = hd.position - nkT.position;
                    if (hv.sqrMagnitude > 1e-6f) headTilt = Vector3.Angle(hv, Vector3.up);
                }
                Line($"{i / 60f,3:F0} | {100f * pv.position.y / 0.867f,5:F0} | {tilt,16:F1} | " +
                     $"{sp,10:F1} | {cp,10:F1} | {nk,10:F1} | {headTilt,10:F1}");
            }
        }

        Line("");
        Line("=== РџР Р•Р”Р•Р›Р« ===");
        foreach (var mn in new[] { "Spine", "Chest", "Neck", "Head" })
            if (limits.ContainsKey(mn))
                Line($"  {mn,-6}: {limits[mn].lo:F0}..{limits[mn].hi:F0}");

        Line("");
        Line($"РјР°РєСЃРёРјР°Р»СЊРЅС‹Р№ РёР·РіРёР± Spine: {worstSpine:F1}В°");
        Line($"РјР°РєСЃРёРјР°Р»СЊРЅС‹Р№ РёР·РіРёР± Chest: {worstChest:F1}В°");

        bool spineOk = limits.ContainsKey("Spine") && worstSpine <= Mathf.Abs(limits["Spine"].lo) + 1f;
        Line(spineOk ? "РЎРџРРќРђ Р’ РџР Р•Р”Р•Р›РђРҐ вЂ” РїСЂРѕР±РѕСЏ РЅРµС‚" : "!!! РџР РћР‘РћР™: СЃРїРёРЅР° РІС‹С…РѕРґРёС‚ Р·Р° РїСЂРµРґРµР»");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float SignedDeg(GameObject root, string name,
                           System.Collections.Generic.Dictionary<string, Quaternion> rest)
    {
        var t = Find(root, name);
        if (t == null || !rest.ContainsKey(name)) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        Quaternion delta = t.localRotation * Quaternion.Inverse(rest[name]);
        Vector3 ax = j != null ? j.axis.normalized : Vector3.right;
        float a = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w);
        return a * Mathf.Rad2Deg;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}