// RoxyAnatomyPlayer.cs — ДЕМО анатомии в плеере: тело стоит, суставы гнутся по очереди.
//
// Зачем: пользователь должен УВИДЕТЬ, что конечности гнутся. В обычном режиме
// тело падает (расслабленное), и суставов не разглядеть. Здесь корень держится
// на месте, а каждая группа суставов по очереди сгибается в своём диапазоне.
using UnityEngine;
using System.Collections.Generic;

public class RoxyAnatomyPlayer : MonoBehaviour
{
    public float stepSeconds = 1.6f;

    ArticulationBody rootAB;
    class Test
    {
        public string label;
        public ArticulationBody ab;
        public ArticulationDriveAxis axis;
        public float to;          // целевой угол, градусы
        public float rest;        // поза покоя
    }

    readonly List<Test> tests = new List<Test>();
    int cur = -1;
    float timer;
    bool returning;

    void Start()
    {
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.LogError("Anat: нет Root_jnt_02"); return; }
        rootAB = root.GetComponent<ArticulationBody>();

        // корень держим на месте, чтобы тело не падало во время демонстрации
        if (rootAB != null)
        {
            rootAB.immovable = true;
            rootAB.useGravity = false;
        }
        // гравитацию выключаем — иначе тело сложится
        Physics.gravity = new Vector3(0f, -0.2f, 0f);

        Add("КОЛЕНО L", "L_Knee_jnt_055", ArticulationDriveAxis.X, -110f);
        Add("КОЛЕНО R", "R_Knee_jnt_059", ArticulationDriveAxis.X, -110f);
        Add("ЛОКОТЬ L", "L_Elbow_jnt_029", ArticulationDriveAxis.X, -110f);
        Add("ЛОКОТЬ R", "R_Elbow_jnt_043", ArticulationDriveAxis.X, -110f);
        Add("БЕДРО L", "L_UpperLeg_jnt_054", ArticulationDriveAxis.X, 80f);
        Add("БЕДРО R", "R_UpperLeg_jnt_058", ArticulationDriveAxis.X, 80f);
        Add("ПЛЕЧО L", "L_Shoulder_jnt_028", ArticulationDriveAxis.Z, 80f);
        Add("ПЛЕЧО R", "R_Shoulder_jnt_042", ArticulationDriveAxis.Z, 80f);
        Add("ШЕЯ", "Neck_jnt_05", ArticulationDriveAxis.X, 30f);
        Add("СПИНА", "Spine_jnt_03", ArticulationDriveAxis.X, 22f);
        Add("ХВОСТ", "TailBase_jnt_062", ArticulationDriveAxis.X, 35f);

        Debug.Log($"Anat: загружено тестов={tests.Count}");

        // все приводы — рабочие (иначе не согнуть)
        foreach (var t in tests)
        {
            var d = Get(t);
            d.stiffness = 8000f; d.damping = 400f; d.forceLimit = 2500f;
            d.target = t.rest;
            Set(t, d);
        }
        NextTest();
    }

    void Add(string label, string bone, ArticulationDriveAxis ax, float to)
    {
        var go = GameObject.Find(bone);
        if (go == null) { Debug.Log($"Anat: {bone} НЕТ"); return; }
        var ab = go.GetComponent<ArticulationBody>();
        if (ab == null) { Debug.Log($"Anat: {bone} без ArticulationBody"); return; }

        float rest = 0f;
        int idx = ax == ArticulationDriveAxis.X ? 0 : ax == ArticulationDriveAxis.Y ? 1 : 2;
        var jp = ab.jointPosition;
        if (idx < jp.dofCount) rest = jp[idx] * Mathf.Rad2Deg;

        tests.Add(new Test { label = label, ab = ab, axis = ax, to = to, rest = rest });
    }

    ArticulationDrive Get(Test t)
        => t.axis == ArticulationDriveAxis.X ? t.ab.xDrive
         : t.axis == ArticulationDriveAxis.Y ? t.ab.yDrive : t.ab.zDrive;

    void Set(Test t, ArticulationDrive d)
    {
        if (t.axis == ArticulationDriveAxis.X) t.ab.xDrive = d;
        else if (t.axis == ArticulationDriveAxis.Y) t.ab.yDrive = d;
        else t.ab.zDrive = d;
    }

    void NextTest()
    {
        // вернуть прошлый сустав в покой
        if (cur >= 0 && cur < tests.Count)
        {
            var prev = tests[cur];
            var dp = Get(prev);
            dp.target = prev.rest;
            Set(prev, dp);
        }

        cur++;
        if (cur >= tests.Count) cur = 0;
        returning = false;
        timer = 0f;

        var t = tests[cur];
        var d = Get(t);
        d.target = Mathf.Clamp(t.to, d.lowerLimit, d.upperLimit);
        Set(t, d);

        Debug.Log($"Anat: ▶ {t.label}: {t.rest:F0}° → {d.target:F0}° " +
                  $"(лимит [{d.lowerLimit:F0};{d.upperLimit:F0}])");
    }

    void FixedUpdate()
    {
        if (tests.Count == 0) return;
        timer += Time.fixedDeltaTime;

        if (!returning && timer >= stepSeconds)
        {
            // вернуть в покой
            var t = tests[cur];
            var d = Get(t);
            d.target = t.rest;
            Set(t, d);
            returning = true;
            timer = 0f;
        }
        else if (returning && timer >= stepSeconds * 0.6f)
        {
            NextTest();
        }

        // контролировать, что угол реально меняется
        if (Time.frameCount % 30 == 0 && cur >= 0 && cur < tests.Count)
        {
            var t = tests[cur];
            var jp = t.ab.jointPosition;
            int idx = t.axis == ArticulationDriveAxis.X ? 0 : t.axis == ArticulationDriveAxis.Y ? 1 : 2;
            float q = idx < jp.dofCount ? jp[idx] * Mathf.Rad2Deg : 0f;
            Debug.Log($"Anat:   {t.label} текущий угол={q:F1}° цель={Get(t).target:F1}°");
        }
    }
}