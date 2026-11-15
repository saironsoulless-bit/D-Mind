// JointProfiler.cs — ИЗМЕРЯЕТ ось сгиба каждого сустава при сборке.
//
// Проблема: у каждого сустава в этой модели СВОЯ ось сгиба (у левого колена Z,
// у правого Y, у локтя вообще другая). Задавать лимиты «на глаз» — гарантированный
// регресс (колени перестают гнуться, хвост раскручивает).
//
// Решение: перед выставлением лимитов кратко проверить каждую ось и определить,
// какая из них даёт движение ВДОЛЬ «вперёд-назад» тела (сагитталь), какая в бок,
// какая скручивает. Затем лимиты ставятся по назначению оси.
using UnityEngine;

public static class JointProfiler
{
    public struct Profile
    {
        public ArticulationDriveAxis flex;      // ось сгиба (вперёд-назад)
        public bool flexPos;                    // +target = вперёд
        public ArticulationDriveAxis side;      // ось отклонения в бок
        public ArticulationDriveAxis twist;     // ось скрутки (осталась)
        public float flexRange;                 // насколько двигает (м)
        public float sideRange;
        public float twistRange;
    }

    // Замеряет профиль сустава. bodyFwd/bodySide/bodyUp — базис тела в мире.
    public static Profile Measure(ArticulationBody ab, Transform child,
                                  Vector3 bodyFwd, Vector3 bodySide, Vector3 bodyUp)
    {
        var p = new Profile
        {
            flex = ArticulationDriveAxis.X, flexPos = true,
            side = ArticulationDriveAxis.Y, twist = ArticulationDriveAxis.Z,
            flexRange = 0f, sideRange = 0f, twistRange = 0f
        };
        if (ab == null || child == null) return p;

        // ЗАПОМИНАЕМ исходные приводы (обычно «замороженные»), чтобы вернуть.
        var origX = ab.xDrive; var origY = ab.yDrive; var origZ = ab.zDrive;

        float[] fwdScore = new float[3];
        float[] sideScore = new float[3];
        float[] upScore = new float[3];
        bool[] posFwd = new bool[3];

        var axes = new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z };

        for (int ai = 0; ai < 3; ai++)
        {
            var ax = axes[ai];

            // восстанавливаем «замороженное» состояние, затем освобождаем ТОЛЬКО эту ось
            Restore(ab, origX, origY, origZ);
            for (int i = 0; i < 15; i++) Physics.Simulate(Time.fixedDeltaTime);
            Vector3 p0 = child.position;

            // двигаем ТОЛЬКО исследуемую ось, остальные держат остальные суставы
            var d = Get(ab, ax);
            d.stiffness = 12000f; d.damping = 400f; d.forceLimit = 3000f;
            d.lowerLimit = -170f; d.upperLimit = 170f;
            d.target = 25f;
            Set(ab, ax, d);

            for (int i = 0; i < 45; i++) Physics.Simulate(Time.fixedDeltaTime);
            Vector3 delta = child.position - p0;

            fwdScore[ai] = Mathf.Abs(Vector3.Dot(delta, bodyFwd));
            sideScore[ai] = Mathf.Abs(Vector3.Dot(delta, bodySide));
            upScore[ai] = Mathf.Abs(Vector3.Dot(delta, bodyUp));
            posFwd[ai] = Vector3.Dot(delta, bodyFwd) > 0f;

            Restore(ab, origX, origY, origZ);
            for (int i = 0; i < 15; i++) Physics.Simulate(Time.fixedDeltaTime);
        }

        // вернуть исходное состояние
        Restore(ab, origX, origY, origZ);

        // классификация: ось с максимальным «вперёд» = сгиб;
        // из остальных: больше вверх = подъём(swing), больше вбок = отведение
        int iFlex = ArgMax(fwdScore);
        int iSide = -1, iTwist = -1;
        float best = -1f;
        for (int i = 0; i < 3; i++)
        {
            if (i == iFlex) continue;
            float s = sideScore[i] + upScore[i];
            if (s > best) { best = s; iSide = i; }
        }
        for (int i = 0; i < 3; i++) if (i != iFlex && i != iSide) { iTwist = i; break; }

        p.flex = axes[iFlex]; p.flexPos = posFwd[iFlex]; p.flexRange = fwdScore[iFlex];
        if (iSide >= 0) { p.side = axes[iSide]; p.sideRange = sideScore[iSide] + upScore[iSide]; }
        if (iTwist >= 0) { p.twist = axes[iTwist]; p.twistRange = sideScore[iTwist] + upScore[iTwist]; }

        // ВАЖНО: возвращаем сустав в исходное состояние
        Zero(ab);
        for (int i = 0; i < 20; i++) Physics.Simulate(Time.fixedDeltaTime);

        return p;
    }

    static int ArgMax(float[] a)
    {
        int k = 0;
        for (int i = 1; i < a.Length; i++) if (a[i] > a[k]) k = i;
        return k;
    }

    public static void Zero(ArticulationBody ab)
    {
        ab.xDrive = C(ab.xDrive); ab.yDrive = C(ab.yDrive); ab.zDrive = C(ab.zDrive);
    }

    // вернуть сохранённые приводы (держат позу, не давая руке болтаться)
    static void Restore(ArticulationBody ab, ArticulationDrive x, ArticulationDrive y, ArticulationDrive z)
    {
        ab.xDrive = x; ab.yDrive = y; ab.zDrive = z;
    }

    static ArticulationDrive C(ArticulationDrive d)
    {
        d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; d.target = 0f;
        return d;
    }

    public static ArticulationDrive Get(ArticulationBody ab, ArticulationDriveAxis ax)
        => ax == ArticulationDriveAxis.X ? ab.xDrive
         : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;

    public static void Set(ArticulationBody ab, ArticulationDriveAxis ax, ArticulationDrive d)
    {
        if (ax == ArticulationDriveAxis.X) ab.xDrive = d;
        else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d;
        else ab.zDrive = d;
    }
}