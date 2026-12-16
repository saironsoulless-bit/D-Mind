using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyHoldBoostProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\hold_boost.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[HB] " + s); }

    [MenuItem("Roxy/Подбор напряжения эталонной позы")]
    public static void Run()
    {
        R.Clear();
        foreach (float boost in new[] { 1f, 2f, 4f, 8f })
            foreach (float width in new[] { 0.171f, 0.228f, 0.25f })
                L($"boost={boost} width={width}: держала {RunOne(boost, width):F2} с");
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float boost, float width)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(width);
        Physics.SyncTransforms();
        mus.RestoreAll();
        // усиливаем напряжение мышц (эталон: «мышцы напряжены сильнее»)
        if (boost > 1.001f)
        {
            foreach (var m in mus.All)
            {
                if (m.joint == null) continue;
                var d = m.joint.slerpDrive;
                d.positionSpring *= boost;
                d.positionDamper *= Mathf.Sqrt(boost);
                d.maximumForce *= boost;
                m.joint.slerpDrive = d;
                m.joint.targetRotation = Quaternion.identity;
            }
        }
        Physics.SyncTransforms();

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");
        float y0 = hips.position.y, t = 0f;
        for (int i = 0; i < 900; i++)
        {
            if (boost > 1.001f) mus.RestoreAll();
            if (boost > 1.001f)
            {
                foreach (var m in mus.All)
                {
                    if (m.joint == null) continue;
                    var d = m.joint.slerpDrive;
                    d.positionSpring = RoxyMuscles.SpringFor(m.group) * boost;
                    d.maximumForce = RoxyMuscles.ForceFor(m.group) * boost;
                    m.joint.slerpDrive = d;
                }
            }
            Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f;
            Vector3 up = (chest.position - hips.position).normalized;
            float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
            if (hips.position.y < y0 - 0.3f || tilt > 40f) break;
        }
        return t;
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
