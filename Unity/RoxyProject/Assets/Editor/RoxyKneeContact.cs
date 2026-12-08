using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// С ЧЕМ СТАЛКИВАЕТСЯ КОЛЕНО ПРИ ПОДЪЁМЕ НОГИ.
///
/// ЗАМЕР (gravity_diag): MeshCollider колена отключён -> 30° вырастает
/// до 65° (+34.5°). Но 65° < 80°. Значит колено сталкивается С ЧЕМ-ТО
/// ЕЩЁ, либо остаток съедает что-то другое.
///
/// Пара бедро<->колено УЖЕ игнорируется (проверено). Значит колено
/// упирается в ТРЕТИЙ объект: стопа/палец/торс/другая нога/рука/декор.
///
/// Здесь: при удержании цели +90° (когда сустав упёрся) находим ВСЕ
/// пересечения колена и бедра через Physics.OverlapBox.
/// </summary>
public static class RoxyKneeContact
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/knee_contact.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 150;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/С чем сталкивается колено")]
    public static void Run()
    {
        R.Clear();
        Line($"# КОНТАКТЫ КОЛЕНА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        var prb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (prb != null) prb.isKinematic = true;

        Line("=== ПЕРЕСЕЧЕНИЯ ПРИ ЦЕЛИ +90° ===");
        Line("");
        foreach (var side in new[] { "Left", "Right" })
        {
            var ht = Find(side + " leg");
            var kt = Find(side + " Knee");
            var ft = Find(side + " Foot");
            if (ht == null || kt == null || ft == null) continue;
            var j = ht.GetComponent<ConfigurableJoint>();

            // держим цель
            mus.RelaxAll();
            j.targetRotation = Quaternion.identity;
            rig.ResetPose();
            Physics.SyncTransforms();
            for (int s = 0; s < SETTLE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            foreach (var rb in rig.bodies)
                if (rb != null && !rb.isKinematic)
                { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();

            string group = RoxyMuscles.GroupOf(ht.name) ?? "hip";
            var d = j.slerpDrive;
            d.positionSpring = RoxyMuscles.SpringFor(group);
            d.positionDamper = RoxyMuscles.DamperFor(group);
            d.maximumForce = RoxyMuscles.ForceFor(group);
            j.slerpDrive = d;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            Physics.SyncTransforms();

            Quaternion rest = ht.localRotation;
            j.targetRotation = Quaternion.AngleAxis(90f, j.axis.normalized);
            Physics.SyncTransforms();
            for (int s = 0; s < DRIVE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            Quaternion delta = ht.localRotation * Quaternion.Inverse(rest);
            float ang = 2f * Mathf.Atan2(
                Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), j.axis.normalized),
                delta.w) * Mathf.Rad2Deg;
            if (ang > 180f) ang -= 360f;

            Line($"--- {side}: достигнуто {ang:F1}° ---");

            // ищем пересечения колена и бедра
            foreach (var probeName in new[] { side + " Knee", side + " leg" })
            {
                var pt = Find(probeName);
                if (pt == null) continue;
                var own = new HashSet<Collider>();
                foreach (var n in new[] { side + " leg", side + " Knee", side + " Foot", side + " Toe" })
                {
                    var t = Find(n);
                    if (t == null) continue;
                    foreach (var c in t.GetComponents<Collider>()) own.Add(c);
                }

                var hits = new HashSet<Collider>();
                foreach (var c in pt.GetComponents<Collider>())
                {
                    if (c == null || !c.enabled) continue;
                    var b = c.bounds;
                    foreach (var o in Physics.OverlapBox(b.center, b.extents * 1.02f,
                                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (o == null || own.Contains(o)) continue;
                        hits.Add(o);
                    }
                }

                Line($"  {probeName}: пересечений {hits.Count}");
                foreach (var h in hits)
                {
                    var rb2 = h.attachedRigidbody;
                    bool isRoxy = rb2 != null && rb2.GetComponentInParent<RagdollRig>() != null;
                    Line($"    {PathOf(h.transform),-42} | слой {h.gameObject.layer} | " +
                         $"{h.GetType().Name.Replace("Collider", ""),-8} | {(isRoxy ? "Roxy" : "декор")}");
                }
            }
            Line("");
        }

        Finish();
    }

    static string PathOf(Transform t)
    {
        var sb = new StringBuilder(t.name);
        var p = t.parent; int g = 0;
        while (p != null && g++ < 2) { sb.Insert(0, p.name + "/"); p = p.parent; }
        return sb.ToString();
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