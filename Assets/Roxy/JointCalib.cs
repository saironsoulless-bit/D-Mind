// JointCalib.cs — авто-калибровка осей суставов.
// Проблема: у каждой кости свои локальные оси (из glTF), поэтому «ось сгиба»
// не совпадает с X/Y/Z предсказуемо. Колено гнулось вперёд («как у козы»).
//
// Решение: на сборке кратко проверить каждую ось и определить:
//   • какая ось даёт движение ВПЕРЁД-НАЗАД (сгиб) — по максимальному |dZ|
//   • знак: +target даёт +dZ (вперёд) или −dZ (назад)
// Затем лимиты ставятся на эту ось с правильным знаком.
using UnityEngine;

public static class JointCalib
{
    public struct Result
    {
        public ArticulationDriveAxis flexAxis;   // ось сгиба
        public bool positiveIsForward;           // +target двигает вперёд?
        public float flexDZ;                     // насколько сильно двигает (для отладки)
    }

    // Определяет ось сгиба и её знак. Перед КАЖДЫМ замером — полный сброс и
    // «отстой», иначе остаточное движение искажает p0 (было: знак плавал).
    public static Result Measure(ArticulationBody ab, Transform child)
    {
        var r = new Result { flexAxis = ArticulationDriveAxis.X, positiveIsForward = true, flexDZ = 0f };
        if (ab == null || child == null) return r;

        float bestAbs = -1f;
        foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
        {
            // 1) ЧИСТЫЙ сброс и отстой
            Zero(ab);
            for (int i = 0; i < 30; i++) Physics.Simulate(Time.fixedDeltaTime);
            Vector3 p0 = child.position;

            // 2) только ПОЛОЖИТЕЛЬНОЕ направление (знак определим из него)
            var d = Get(ab, ax);
            d.stiffness = 10000f; d.damping = 300f; d.forceLimit = 1500f;
            d.lowerLimit = -120f; d.upperLimit = 120f; d.target = 25f;
            Set(ab, ax, d);

            for (int i = 0; i < 40; i++) Physics.Simulate(Time.fixedDeltaTime);
            float dz = child.position.z - p0.z;

            if (Mathf.Abs(dz) > bestAbs)
            {
                bestAbs = Mathf.Abs(dz);
                r.flexAxis = ax;
                r.positiveIsForward = dz > 0f;
                r.flexDZ = dz;
            }

            // 3) снова сброс перед следующей осью
            Zero(ab);
            for (int i = 0; i < 30; i++) Physics.Simulate(Time.fixedDeltaTime);
        }
        return r;
    }

    static void Zero(ArticulationBody ab)
    {
        ab.xDrive = Clear(ab.xDrive);
        ab.yDrive = Clear(ab.yDrive);
        ab.zDrive = Clear(ab.zDrive);
    }

    static ArticulationDrive Get(ArticulationBody ab, ArticulationDriveAxis ax)
    {
        if (ax == ArticulationDriveAxis.X) return ab.xDrive;
        if (ax == ArticulationDriveAxis.Y) return ab.yDrive;
        return ab.zDrive;
    }

    static void Set(ArticulationBody ab, ArticulationDriveAxis ax, ArticulationDrive d)
    {
        if (ax == ArticulationDriveAxis.X) ab.xDrive = d;
        else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d;
        else ab.zDrive = d;
    }

    static ArticulationDrive Clear(ArticulationDrive d)
    {
        d.lowerLimit = -180f; d.upperLimit = 180f;
        d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; d.target = 0f;
        return d;
    }

    // Ставит лимиты на найденную ось сгиба. flexLo/flexHi — «человеческие»
    // значения, где отрицательное = сгиб назад (для колена/локтя).
    public static void Apply(ArticulationBody ab, Result r, float flexLo, float flexHi,
                             float sideLimit = 12f)
    {
        if (ab == null) return;

        // если +target двигает ВПЕРЁД, то «назад» = отрицательный target.
        // Для колена нужно только назад → диапазон (−140, 0) при positiveIsForward.
        float lo, hi;
        if (r.positiveIsForward) { lo = flexLo; hi = flexHi; }
        else { lo = -flexHi; hi = -flexLo; }   // инверсия знака при обратной оси

        SetAxis(ab, ArticulationDriveAxis.X,
                r.flexAxis == ArticulationDriveAxis.X ? lo : -sideLimit,
                r.flexAxis == ArticulationDriveAxis.X ? hi : sideLimit);
        SetAxis(ab, ArticulationDriveAxis.Y,
                r.flexAxis == ArticulationDriveAxis.Y ? lo : -sideLimit,
                r.flexAxis == ArticulationDriveAxis.Y ? hi : sideLimit);
        SetAxis(ab, ArticulationDriveAxis.Z,
                r.flexAxis == ArticulationDriveAxis.Z ? lo : -sideLimit,
                r.flexAxis == ArticulationDriveAxis.Z ? hi : sideLimit);
    }

    static void SetAxis(ArticulationBody ab, ArticulationDriveAxis ax, float lo, float hi)
    {
        ArticulationDrive d;
        if (ax == ArticulationDriveAxis.X) d = ab.xDrive;
        else if (ax == ArticulationDriveAxis.Y) d = ab.yDrive;
        else d = ab.zDrive;

        d.lowerLimit = lo; d.upperLimit = hi;
        d.stiffness = 0f; d.damping = 20f; d.forceLimit = 500f;
        d.target = 0f;

        if (ax == ArticulationDriveAxis.X) ab.xDrive = d;
        else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d;
        else ab.zDrive = d;
    }
}