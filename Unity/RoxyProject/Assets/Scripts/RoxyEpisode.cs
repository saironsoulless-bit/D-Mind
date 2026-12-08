using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// ЕДИНАЯ ФУНКЦИЯ ЗАМЕРА — ОДНА ДЛЯ ТРЕНЕРА И ДЛЯ ТЕСТА.
///
/// ЗАМЕР (расхождение): обучение показывало «прошла 1.39 м, высота 98%»,
/// а тот же мозг в тесте падал назад на 79 см. Причина — РАЗНЫЕ условия
/// старта: тренер не вызывал ResetPose() под фиксатором, а тест вызывал.
/// Разные стартовые позы -> разные результаты -> я не мог понять,
/// что реально происходит.
///
/// Теперь ОДИН код:
///   PrepareStance()  — поставить в стойку (ровно как в тесте)
///   RunEpisode()     — прогнать эпизод и вернуть ЧЕСТНЫЕ метрики
///
/// И тренер, и тест вызывают ЭТО. Тогда «прошла 1.39 м» в логе обучения
/// означает ровно то же, что в замере.
/// </summary>
public static class RoxyEpisode
{
    /// <summary>Что получилось за эпизод.</summary>
    public struct Result
    {
        public float forwardMeters;    // прошла вперёд, м
        public float minHeightPct;     // минимальная высота таза, %
        public float endHeightPct;     // конечная высота, %
        public float kneeAmpL, kneeAmpR;   // амплитуда коленей, °
        public float footLiftL, footLiftR; // подъём стоп, см
        public float footStepL, footStepR; // вынос стоп, см
        public float comErrorCm;       // ошибка ЦМ, см
        public float fallTimeSec;      // когда упала (-1 = не упала)
        public bool fell;
        public float phaseLoops;       // сколько полных кругов фазы

        /// <summary>ЕСТЬ ЛИ НАСТОЯЩИЙ ШАГ: стопа поднимается И выносится, и не упала.</summary>
        public bool HasRealStep =>
            !fell && (footLiftL > 3f || footLiftR > 3f)
                  && (footStepL > 10f || footStepR > 10f);

        public override string ToString() =>
            $"вперёд {forwardMeters:F2} м, высота {minHeightPct:F0}%, " +
            $"колено Л{kneeAmpL:F0}° П{kneeAmpR:F0}°, " +
            $"подъём стоп Л{footLiftL:F1} П{footLiftR:F1} см, " +
            $"вынос Л{footStepL:F1} П{footStepR:F1} см, " +
            $"ЦМ {comErrorCm:F1} см, " +
            (fell ? $"УПАЛА на {fallTimeSec:F1} с" : "не упала");
    }

    /// <summary>
    /// СТАРТОВЫЙ ТОЛЧОК: начать эпизод с НОГИ В ВОЗДУХЕ.
    ///
    /// ЗАМЕР (step_test): и стойкий, и обученный мозг давали вперёд 0.04 м
    /// при высоте 99% — она ВЫБИРАЕТ СТОЯТЬ, потому что стоять безопасно,
    /// а шаг ломает стойку. Пространство поиска слишком велико, и награда
    /// за стояние всегда доступна.
    ///
    /// РЕШЕНИЕ (пункт 1 из плана): НЕ ДАВАТЬ СТОЯТЬ. Эпизод начинается
    /// с позы из клипа, где одна нога уже поднята и вынесена. Стоять
    /// физически невозможно — надо поставить ногу, то есть сделать шаг.
    /// </summary>
    public static void PushIntoGait(RagdollRig rig, RoxyMuscles mus, RoxyGait gait,
                                    string[] motorJoints, float phase)
    {
        if (gait == null || mus == null) return;

        gait.Sample(phase * gait.Duration, out var ang);
        if (ang == null) return;

        for (int i = 0; i < motorJoints.Length; i++)
        {
            int col = gait.IndexOf(motorJoints[i]);
            if (col < 0 || col >= ang.Length) continue;
            mus.SetTarget(motorJoints[i], ang[col]);
        }
        Physics.SyncTransforms();
    }

    /// <summary>
    /// ПОСТАВИТЬ В СТОЙКУ — РОВНО ТА ЖЕ ПОСЛЕДОВАТЕЛЬНОСТЬ, ЧТО В ТЕСТЕ.
    /// Возвращает высоту таза в стойке.
    /// </summary>
    public static float PrepareStance(RagdollRig rig, RoxyMuscles mus, RoxyBalance body)
    {
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();              // <-- ЭТО ПРОПУСКАЛ ТРЕНЕР
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        mus.RelaxAll();
        Physics.SyncTransforms();

        rig.ResetPose();
        Physics.SyncTransforms();

        // ПРОГРЕВ: 5 шагов, чтобы тела «уселись» на пол.
        for (int w = 0; w < 5; w++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        // ОБНУЛИТЬ СКОРОСТИ И ВЕРНУТЬ ПОЗУ ПОСЛЕ ПРОГРЕВА.
        //
        // ЗАМЕР (diff_probe): h0 был 0.867 / 0.871 / 0.867 — РАЗНЫЙ.
        // Значит стартовая поза не восстанавливалась точно: прогрев
        // «сдвигал» тела, и следующий эпизод стартовал из другой позы.
        // Отсюда разброс времени падения 2.2 / 2.4 / 3.2 с.
        //
        // Теперь: прогрев -> обнулить скорости -> ВЕРНУТЬ ПОЗУ -> замерить.
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }

        rig.ResetPose();              // вернуть позу ПОСЛЕ прогрева
        Physics.SyncTransforms();

        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        if (body != null) body.ResetState();

        return rig.pelvis != null ? rig.pelvis.position.y : 0f;
    }

    /// <summary>
    /// ПРОГНАТЬ ЭПИЗОД и вернуть честные метрики.
    /// </summary>
    /// <param name="steps">шагов физики (60 = 1 секунда)</param>
    /// <param name="gaitSlowdown">замедление фазы (3 = как в обучении)</param>
    public static Result RunEpisode(
        RagdollRig rig, RoxyMuscles mus, RoxyBalance body, RoxySpinalCord cord,
        GameObject root, Transform[] joints, float h0, int steps, float gaitSlowdown)
    {
        var res = new Result { fallTimeSec = -1f };

        // точка отсчёта
        Vector3 start = rig.pelvis.position;
        var rest = new Dictionary<Transform, Quaternion>();
        foreach (var j in joints) if (j != null) rest[j] = j.localRotation;

        var minAng = new Dictionary<Transform, float>();
        var maxAng = new Dictionary<Transform, float>();
        foreach (var j in joints) { if (j != null) { minAng[j] = 999f; maxAng[j] = -999f; } }

        Transform fl = Find(root, "Left Foot"), fr = Find(root, "Right Foot");
        Transform kl = Find(root, "Left Knee"), kr = Find(root, "Right Knee");
        float floorY = 0f;
        var flRest = fl != null ? fl.position : Vector3.zero;
        var frRest = fr != null ? fr.position : Vector3.zero;

        float minH = h0, sumCom = 0f;
        int n = 0;
        float phase = 0f, prevPhase = 0f, loops = 0f;
        const float DT = 1f / 60f;

        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        Vector3 pvStart = rig.pelvis.position;

        for (int i = 0; i < steps; i++)
        {
            if (cord != null && gaitSlowdown > 0f)
            {
                phase += DT / gaitSlowdown;
                cord.gaitPhase = Mathf.Repeat(phase, 1f);
                if (cord.gaitPhase < prevPhase - 0.5f) loops++;
                prevPhase = cord.gaitPhase;
            }

            if (cord != null) cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            if (body != null) body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            if (body != null) sumCom += body.comError;

            // стопы
            if (fl != null)
            {
                float y = fl.position.y - floorY;
                float z = fl.position.z - pvStart.z;
                minFlY = Mathf.Min(minFlY, y); maxFlY = Mathf.Max(maxFlY, y);
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
            }
            if (fr != null)
            {
                float y = fr.position.y - floorY;
                float z = fr.position.z - pvStart.z;
                minFrY = Mathf.Min(minFrY, y); maxFrY = Mathf.Max(maxFrY, y);
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
            }

            // амплитуда суставов
            foreach (var j in joints)
            {
                if (j == null || !rest.ContainsKey(j)) continue;
                var jj = j.GetComponent<ConfigurableJoint>();
                Quaternion d = j.localRotation * Quaternion.Inverse(rest[j]);
                Vector3 ax = jj != null ? jj.axis.normalized : Vector3.right;
                float a = Mathf.Abs(2f * Mathf.Atan2(
                    Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg);
                if (a < minAng[j]) minAng[j] = a;
                if (a > maxAng[j]) maxAng[j] = a;
            }

            if (res.fallTimeSec < 0f && h < h0 * 0.70f) res.fallTimeSec = i * DT;
            n++;
        }

        res.fell = res.fallTimeSec >= 0f;
        res.forwardMeters = Vector3.Dot(rig.pelvis.position - start, Vector3.forward);
        res.minHeightPct = 100f * minH / Mathf.Max(0.01f, h0);
        res.endHeightPct = 100f * rig.pelvis.position.y / Mathf.Max(0.01f, h0);
        res.comErrorCm = n > 0 ? sumCom / n * 100f : 0f;
        res.phaseLoops = loops;

        if (kl != null && minAng.ContainsKey(kl)) res.kneeAmpL = maxAng[kl] - minAng[kl];
        if (kr != null && minAng.ContainsKey(kr)) res.kneeAmpR = maxAng[kr] - minAng[kr];

        res.footLiftL = (maxFlY - minFlY) * 100f;
        res.footLiftR = (maxFrY - minFrY) * 100f;
        res.footStepL = (maxFlZ - minFlZ) * 100f;
        res.footStepR = (maxFrZ - minFrZ) * 100f;

        return res;
    }

    public static Transform Find(GameObject root, string n)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}