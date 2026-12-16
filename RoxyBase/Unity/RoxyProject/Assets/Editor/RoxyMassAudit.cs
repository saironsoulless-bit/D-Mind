using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyMassAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\mass_audit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[MASS] " + s); }

    // Человеческие доли массы тела (Dempster / de Leva, % от общей массы):
    // голова+шея 7.3-8.1; туловище (грудь+живот+таз) ~48-50; бедро 2x(9.7-10.0);
    // голень 2x(4.3-4.6); стопа 2x(1.4); плечо 2x(2.7-2.8); предплечье 2x(1.6);
    // кисть 2x(0.6); стопа+палец у нас разделены.
    [MenuItem("Roxy/Аудит масс сегментов")]
    public static void Run()
    {
        R.Clear();
        L("# АУДИТ МАСС СЕГМЕНТОВ " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        float total = 0f;
        foreach (var rb in rig.bodies) if (rb != null) total += rb.mass;
        L($"всего: {total:F2} кг, тел: {rig.bodies.Length}");
        L("");
        L("Кость | масса, кг | % тела");
        var names = new System.Collections.Generic.List<string>();
        var masses = new System.Collections.Generic.List<float>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            names.Add(rb.name); masses.Add(rb.mass);
        }
        for (int i = 0; i < names.Count; i++)
            L($"{names[i],-22} {masses[i],7:F2}  {100f * masses[i] / total,6:F2}%");

        // суммарно по группам
        string[] head = { "Head", "Neck" };
        float mh = 0f; foreach (var rb in rig.bodies) if (rb != null && Array.IndexOf(head, rb.name) >= 0) mh += rb.mass;
        L("");
        L($"ГОЛОВА+ШЕЯ: {mh:F2} кг = {100f * mh / total:F2}% (человеческое 7.3-8.1%)");
        L($"нужно для 7.5%: {0.075f * total:F2} кг, т.е. +{0.075f * total - mh:F2} кг");
        WriteHeadImpulseTest();

        // ---- ПРОВЕРКА ПРАВКИ МАССЫ ГОЛОВЫ: 6.8/1.4, донор — хвост ----
        L("");
        L("=== ПРОВЕРКА ПРАВКИ: Head 6.80, Neck 1.40, донор Tail ===");
        var headTp = Find(root, "Head"); var neckTp = Find(root, "Neck");
        float add = 0f;
        if (headTp != null) { var rbH = headTp.GetComponent<Rigidbody>(); float d = 6.80f - rbH.mass; rbH.mass = 6.80f; add += d; }
        if (neckTp != null) { var rbN = neckTp.GetComponent<Rigidbody>(); float d = 1.40f - rbN.mass; rbN.mass = 1.40f; add += d; }
        float rem = 0f;
        for (int ti = 1; ti <= 5; ti++)
        {
            var tt = Find(root, "Tail " + ti); if (tt == null) continue;
            var rbT = tt.GetComponent<Rigidbody>(); if (rbT == null) continue;
            float take = Mathf.Min(rbT.mass - 0.05f, Mathf.Max(0f, add - rem));
            rbT.mass -= take; rem += take;
        }
        // остаток добираем с ВОЛОС (тоже декор, вне управления и коллизий)
        {
            foreach (var nm in new[] { "Back Hair 1", "Back Hair 2", "Back Hair 3", "Back Hair 4", "Green Hair 1", "Green Hair 2", "Green Hair 3", "Green Hair 4" })
            {
                if (add - rem <= 0.01f) break;
                var th = Find(root, nm); if (th == null) continue;
                var rbh = th.GetComponent<Rigidbody>(); if (rbh == null) continue;
                float take = Mathf.Min(rbh.mass - 0.02f, Mathf.Max(0f, add - rem));
                rbh.mass -= take; rem += take;
            }
        }
        float tot2 = 0f; foreach (var rb in rig.bodies) if (rb != null) tot2 += rb.mass;
        L($"добавлено голове/шее: +{add:F2} кг, снято с хвоста: {rem:F2} кг, итого тела: {tot2:F2} кг");
        // нейтраль шеи под гравитацией с активным приводом: сползает ли поза
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        WriteNeutralPoseTest(root, rig, root.GetComponent<RoxyMuscles>());
        WriteHeadImpulseTest();

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void WriteNeutralPoseTest(GameObject root, RagdollRig rig, RoxyMuscles mus)
    {
        L("");
        L("=== НЕЙТРАЛЬНАЯ ПОЗА ШЕИ ПОД ГРАВИТАЦИЕЙ (новая масса), 3 с ===");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var hips = Find(root, "Hips"); var chest = Find(root, "Chest"); var neck = Find(root, "Neck"); var head = Find(root, "Head");
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        // ВАЖНО: фиксируем ВЕСЬ торс и ноги, иначе тест меряет падение корпуса,
        // а не просадку шеи под новой массой головы.
        foreach (var nm in new[] { "Hips", "Spine", "Chest", "Left leg", "Right leg", "Left Knee", "Right Knee", "Left Foot", "Right Foot", "Left Toe", "Right Toe" })
        {
            var trF = Find(root, nm); if (trF == null) continue;
            var rbF = trF.GetComponent<Rigidbody>(); if (rbF != null) rbF.isKinematic = true;
        }
        Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        // только шея/голова активны, цель = 0 (нейтраль)
        mus.SetActivation("Neck", 1f); mus.SetActivation("Head", 1f);
        mus.SetTarget2D("Neck", 0f, 0f); mus.SetTarget2D("Head", 0f, 0f);
        float t = 0f;
        float maxHead = 0f, maxNeck = 0f;
        for (int i = 0; i < 180; i++)
        {
            Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f;
            // угол между цепочкой Neck->Head и её начальным направлением
            float aN = Vector3.Angle(chest.up, neck.up);
            float aH = Vector3.Angle(chest.up, head.up);
            if (aN > maxNeck) maxNeck = aN;
            if (aH > maxHead) maxHead = aH;
            if (i == 59 || i == 179)
                L($"  t={t:F1} с: шея {aN:F1}°, голова {aH:F1}° (от вертикали груди)");
        }
        L($"  макс за 3 с: шея {maxNeck:F1}°, голова {maxHead:F1}° (лимит 20°)");
        // пробуем усиленный drive шеи: 850/34/150 -> 1500/60/400
        var cjN = neck.GetComponent<ConfigurableJoint>(); var cjH = head.GetComponent<ConfigurableJoint>();
        foreach (var cj in new[] { cjN, cjH })
        {
            if (cj == null) continue;
            var d = cj.slerpDrive; d.positionSpring = 1500f; d.positionDamper = 60f; d.maximumForce = 400f; cj.slerpDrive = d;
        }
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false); Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        mus.SetActivation("Neck", 1f); mus.SetActivation("Head", 1f);
        mus.SetTarget2D("Neck", 0f, 0f); mus.SetTarget2D("Head", 0f, 0f);
        float mN2 = 0f, mH2 = 0f;
        for (int i = 0; i < 180; i++)
        {
            Physics.Simulate(1f / 60f); Physics.SyncTransforms();
            float aN = Vector3.Angle(chest.up, neck.up), aH = Vector3.Angle(chest.up, head.up);
            if (aN > mN2) mN2 = aN; if (aH > mH2) mH2 = aH;
        }
        L($"  с drive 1500/60/400: макс шея {mN2:F1}°, голова {mH2:F1}°");
        L("  (сползание к лимиту = привод не держит новую массу; малые углы = держит)");
    }

    // ЭМПИРИЧЕСКИЙ ТЕСТ ДЕМПФЕРА: подвешиваем торс, даём шее импульс, считаем колебания.
    static void WriteHeadImpulseTest()
    {
        L("");
        L("=== ТЕСТ ДЕМПФЕРА ШЕИ (импульс -> число колебаний до затухания) ===");
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        mus.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        // БЕЗ ГРАВИТАЦИИ: иначе голова просто оседает до лимита и тест
        // показывает не затухание, а падение в упор.
        Physics.gravity = Vector3.zero;

        var head = Find(root, "Head"); var chest = Find(root, "Chest");
        foreach (var nm in new[] { "Hips", "Spine", "Chest", "Left leg", "Right leg", "Left Knee", "Right Knee", "Left Foot", "Right Foot" })
        {
            var tr2 = Find(root, nm); if (tr2 == null) continue;
            var rb = tr2.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
        }
        rig.SetFrozen(false); Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 1f);
        // шею расслабим, чтобы измерять именно демпфер привода: с активным
        // приводом пружина тянет в позу и глушит колебания
        mus.SetActivation("Neck", 1f); mus.SetActivation("Head", 1f);
        // импульс по голове
        var hrb = head.GetComponent<Rigidbody>();
        float before = 0f;
        var angles = new System.Collections.Generic.List<float>();
        hrb.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
        hrb.AddTorque(new Vector3(12f, 0f, 0f), ForceMode.Impulse);
        float t = 0f;
        for (int i = 0; i < 240; i++)
        {
            Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f;
            float a = Vector3.Angle(chest.up, head.up);
            angles.Add(a);
        }
        // считаем пересечения нуля вокруг среднего и амплитуду
        float mx = 0f; foreach (var a in angles) if (a > mx) mx = a;
        int crossings = 0; float prev = angles[0];
        for (int i = 1; i < angles.Count; i++)
        {
            if ((prev - mx * 0.5f) * (angles[i] - mx * 0.5f) < 0f) crossings++;
            prev = angles[i];
        }
        L($"макс отклонение головы от груди: {mx:F1}°, пересечений половины амплитуды: {crossings} (колебаний ~{crossings / 2})");
        L($"затухание: амплитуда в 0.5 с {angles[30]:F1}°, в 2 с {angles[120]:F1}°, в 4 с {angles[239]:F1}°");
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
