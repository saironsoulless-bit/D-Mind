using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// РАЗВЕСОВКА РЭГДОЛЛА ROXY.
///
/// База — таблица Демпстера (стандарт биомеханики):
///   Голова+шея        8.1 %
///   Туловище         49.7 %
///   Плечо (каждое)    2.8 %
///   Предплечье        1.6 %
///   Кисть             0.6 %
///   Бедро            10.0 %
///   Голень            4.65 %
///   Стопа             1.45 %
///   Сумма           100.0 %
///
/// Хвост, уши, волосы, челюсть и глаза НЕ добавляются сверху —
/// они вырезаются из доли туловища (49.7 %) и головы (8.1 %),
/// иначе сумма превысила бы 100 %.
///
/// Внутри каждой группы веса относительные и нормируются на долю группы,
/// поэтому сумма масс ВСЕГДА равна ровно заданному totalMass.
/// </summary>
public static class RagdollProfile
{
    public const float DefaultTotalMass = 105f;   // Roxy: 90–120 кг

    /// <summary>Группы сегментов: имя группы -> (доля массы, {кость, относительный вес}).</summary>
    public static readonly (string name, float share, (string bone, float w)[] bones)[] Groups =
    {
        ("голова+шея", 0.081f, new (string, float)[]
        {
            ("Neck", 6f), ("Head", 22f), ("Jaw", 3f),
            ("Jaw_Jiggle_jnt_09_14", 0.3f), ("Jaw_Jiggle_jnt_end_092_15", 0.1f),
            ("Jaw_end", 0.2f),
            ("L_EyeALL_jnt_010_16", 0.4f), ("R_EyeALL_jnt_014_23", 0.4f),
            ("Left EyeBall", 0.9f), ("Right EyeBall", 0.9f),
            ("L_Eye_jnt_end_093_18", 0.1f), ("R_Eye_jnt_end_096_25", 0.1f),
            ("Left Upper EyeLID", 0.25f), ("Left Lower EyeLID", 0.25f),
            ("Right Upper EyeLID", 0.25f), ("Right Lower EyeLID", 0.25f),
            ("L_UpperEyelid_jnt_end_094_20", 0.1f), ("L_LowerEyelid_jnt_end_095_22", 0.1f),
            ("R_UpperEyelid_jnt_end_097_27", 0.1f), ("R_LowerEyelid_jnt_end_098_29", 0.1f),
            ("HeadMiddle_Jiggle_jnt_033_51", 0.4f),
            ("Snout_Jiggle_jnt_034_52", 0.5f), ("Snout_Jiggle_jnt_end_0105_53", 0.15f),
            ("Left Ear", 1.6f), ("Right Ear", 1.6f),
            ("Left Ear Ring", 0.3f), ("Right Ear Ring", 0.3f),
            ("L_EarEND_jnt_020_33", 0.8f), ("R_EarEND_jnt_023_38", 0.8f),
            ("L_EarEND_jnt_end_0100_34", 0.15f), ("R_EarEND_jnt_end_0102_39", 0.15f),
            ("L_Earing_jnt_end_099_32", 0.1f), ("R_Earing_jnt_end_0101_37", 0.1f),
            ("Back Hair 1", 0.7f), ("Back Hair 2", 0.7f),
            ("Back Hair 3", 0.7f), ("Back Hair 4", 0.7f),
            ("HairEND_jnt_032_49", 0.4f), ("HairEND_jnt_end_0104_50", 0.12f),
            ("Green Hair 1", 0.35f), ("Green Hair 2", 0.35f),
            ("Green Hair 3", 0.35f), ("Green Hair 4", 0.35f),
            ("Green Hair 4_end", 0.12f),
            ("FrontHairD_jnt_end_0103_44", 0.1f),
            ("Back Hair 4_end", 0.12f),
            ("Left EyeBall_end", 0.1f), ("Right EyeBall_end", 0.1f),
            ("Left Upper EyeLID_end", 0.08f), ("Left Lower EyeLID_end", 0.08f),
            ("Right Upper EyeLID_end", 0.08f), ("Right Lower EyeLID_end", 0.08f),
            ("Left Ear Ring_end", 0.08f), ("Right Ear Ring_end", 0.08f),
        }),

        ("туловище", 0.497f, new (string, float)[]
        {
            ("Hips", 30f), ("Spine", 17f), ("Chest", 35f),
            ("Left Shoulder", 4f), ("Right Shoulder", 4f),
            ("L_ShoulderPad_jnt_049_75", 0.8f), ("R_ShoulderPad_jnt_050_77", 0.8f),
            ("L_ShoulderPad_jnt_end_0113_76", 0.15f), ("R_ShoulderPad_jnt_end_0114_78", 0.15f),
            ("Spine1_Jiggle_jnt_065_100", 0.6f), ("Spine1_Jiggle_jnt_end_0120_101", 0.15f),
            ("Root_Jiggle_jnt_078_120", 0.4f), ("Root_Jiggle_jnt_end_0127_121", 0.1f),
            ("L_Elbow_Jiggle_jnt_047_71", 0.24f), ("R_Elbow_Jiggle_jnt_063_96", 0.24f),
            ("L_Elbow_Jiggle_jnt_end_0111_72", 0.08f), ("R_Elbow_Jiggle_jnt_end_0118_97", 0.08f),
            ("L_Shoulder_Jiggle_jnt_048_73", 0.3f), ("R_Shoulder_Jiggle_jnt_064_98", 0.3f),
            ("L_Shoulder_Jiggle_jnt_end_0112_74", 0.08f), ("R_Shoulder_Jiggle_jnt_end_0119_99", 0.08f),
            ("Tail 1", 1.4f), ("Tail 2", 1.1f), ("Tail 3", 1.0f),
            ("Tail 4", 0.8f), ("Tail 5", 0.7f),
            ("TipA", 0.35f), ("TipB", 0.18f),
            ("TailF_jnt_084_127", 0.08f), ("TailEND_jnt_085_128", 0.08f),
            ("TailEND_jnt_end_0128_129", 0.05f), ("Tail 5_end", 0.05f),
        }),

        ("плечо L", 0.028f, new (string, float)[] { ("Left Arm", 1f) }),
        ("плечо R", 0.028f, new (string, float)[] { ("Right Arm", 1f) }),
        ("предплечье L", 0.016f, new (string, float)[] { ("Left Elbow", 1f) }),
        ("предплечье R", 0.016f, new (string, float)[] { ("Right Elbow", 1f) }),

        ("кисть L", 0.006f, new (string, float)[]
        {
            ("Left Hand", 8f),
            ("Left Index 1", 1f), ("Left Index 2", 1f), ("Left Index 3", 1f),
            ("L_IndexB_jnt_end_0109_67", 0.3f), ("Left Index 3_end", 0.2f),
            ("Left Middle 1", 1f), ("Left Middle 2", 1f), ("Left Middle 3", 1f),
            ("L_MiddleB_jnt_end_0108_64", 0.3f), ("Left Middle 3_end", 0.2f),
            ("Left Ring 1", 1f), ("Left Ring 2", 1f), ("Left Ring 3", 1f),
            ("Left Ring 3_end", 0.2f),
            ("Left Pinky 1", 1f), ("Left Pinky 2", 1f), ("Left Pinky 3", 1f),
            ("L_PinkyB_jnt_end_0107_61", 0.3f), ("Left Pinky 3_end", 0.2f),
            ("Left Thumb 1", 1f), ("Left Thumb 2", 1f), ("Left Thumb 3", 1f),
            ("L_ThumbB_jnt_end_0110_70", 0.3f), ("Left Thumb 3_end", 0.2f),
        }),
        ("кисть R", 0.006f, new (string, float)[]
        {
            ("Right Hand", 8f),
            ("Right Index 1", 1f), ("Right Index 2", 1f), ("Right Index 3", 1f),
            ("R_IndexB_jnt_end_00_92", 0.3f), ("Right Index 3_end", 0.2f),
            ("Right Middle 1", 1f), ("Right Middle 2", 1f), ("Right Middle 3", 1f),
            ("R_MiddleB_jnt_end_0117_89", 0.3f), ("Right Middle 3_end", 0.2f),
            ("Right Ring 1", 1f), ("Right Ring 2", 1f), ("Right Ring 3", 1f),
            ("Right Ring 3_end", 0.2f),
            ("Right Pinky 1", 1f), ("Right Pinky 2", 1f), ("Right Pinky 3", 1f),
            ("R_PinkyB_jnt_end_0116_86", 0.3f), ("Right Pinky 3_end", 0.2f),
            ("Right Thumb 1", 1f), ("Right Thumb 2", 1f), ("Right Thumb 3", 1f),
            ("R_ThumbB_jnt_end_01_95", 0.3f), ("Right Thumb 3_end", 0.2f),
        }),

        ("бедро L", 0.100f, new (string, float)[]
        {
            ("Left leg", 20f),
            ("L_UpperLeg_Jiggle_jnt_071_109", 0.6f),
            ("L_UpperLeg_Jiggle_jnt_end_0123_110", 0.15f),
            ("L_Knee_Jiggle_jnt_070_107", 0.6f),
            ("L_Knee_Jiggle_jnt_end_0122_108", 0.15f),
        }),
        ("бедро R", 0.100f, new (string, float)[]
        {
            ("Right leg", 20f),
            ("R_UpperLeg_Jiggle_jnt_077_118", 0.6f),
            ("R_UpperLeg_Jiggle_jnt_end_0126_119", 0.15f),
            ("R_Knee_Jiggle_jnt_076_116", 0.6f),
            ("R_Knee_Jiggle_jnt_end_0125_117", 0.15f),
        }),
        ("голень L", 0.0465f, new (string, float)[] { ("Left Knee", 1f) }),
        ("голень R", 0.0465f, new (string, float)[] { ("Right Knee", 1f) }),
        ("стопа L", 0.0145f, new (string, float)[]
        {
            ("Left Foot", 4f), ("Left Toe", 1f),
            ("Left Toe_end", 0.25f), ("L_Toe_jnt_end_0121_106", 0.2f),
        }),
        ("стопа R", 0.0145f, new (string, float)[]
        {
            ("Right Foot", 4f), ("Right Toe", 1f),
            ("Right Toe_end", 0.25f), ("R_Toe_jnt_end_0124_115", 0.2f),
        }),
    };

    /// <summary>Считает массы по костям. Возвращает dict имя->масса и пишет отчёт.</summary>
    public static Dictionary<string, float> Compute(float totalMass, out string report)
    {
        var result = new Dictionary<string, float>();
        var sb = new StringBuilder();
        float shareSum = 0f;
        foreach (var g in Groups) shareSum += g.share;

        sb.AppendLine($"[MASS] totalMass={totalMass:F2} кг, сумма долей групп={shareSum:P2}");

        foreach (var g in Groups)
        {
            float raw = 0f;
            foreach (var b in g.bones) raw += b.w;
            float groupMass = totalMass * g.share / shareSum;
            float scale = groupMass / raw;

            foreach (var b in g.bones)
                result[b.bone] = b.w * scale;

            sb.AppendLine($"[MASS]   {g.name,-14} доля={g.share:P2}  масса={groupMass,7:F2} кг  костей={g.bones.Length}");
        }

        float sum = 0f;
        foreach (var kv in result) sum += kv.Value;
        sb.AppendLine($"[MASS] ИТОГО: {result.Count} костей с весами, {sum:F3} кг (задано {totalMass:F3})");
        report = sb.ToString();
        return result;
    }

    /// <summary>
    /// Применяет массы к телам. Кости, не попавшие в таблицу (если такие есть),
    /// получают средний остаток, чтобы сумма сохранилась ровно.
    /// </summary>
    public static float Apply(Rigidbody[] bodies, float totalMass, out string report)
    {
        var masses = Compute(totalMass, out report);
        var sb = new StringBuilder(report);

        int named = 0;
        var unnamed = new List<Rigidbody>();
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            if (masses.TryGetValue(rb.name, out float m)) { rb.mass = m; named++; }
            else unnamed.Add(rb);
        }

        // остаток распределяем поровну между не попавшими в таблицу
        if (unnamed.Count > 0)
        {
            float assigned = 0f;
            foreach (var rb in bodies) if (rb != null) assigned += rb.mass;
            float rest = Mathf.Max(0f, totalMass - assigned);
            float each = rest / unnamed.Count;
            foreach (var rb in unnamed) rb.mass = Mathf.Max(each, 0.02f);
            sb.AppendLine($"[MASS] не в таблице: {unnamed.Count} костей, по {each:F3} кг — {string.Join(", ", unnamed.ConvertAll(r => r.name))}");
        }

        float total = 0f;
        foreach (var rb in bodies) if (rb != null) total += rb.mass;
        sb.AppendLine($"[MASS] применено к {named} из {bodies.Length} тел; сумма масс = {total:F3} кг");

        report = sb.ToString();
        return total;
    }
}
