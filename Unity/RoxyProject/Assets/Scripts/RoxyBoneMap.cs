using System.Collections.Generic;

/// <summary>
/// Маппинг костей Roxy: FBX (мастер, людской скелет) <- GLB (источник анимаций).
///
/// Мастер-скелет — FBX. Он эталон для будущего обучения
/// (стоять, ходить, баланс), поэтому волчьи анимации переносятся НА НЕГО.
///
/// Имена в FBX сдвинуты на сегмент относительно GLB:
///   FBX "Left Arm"   = плечо       (GLB L_Elbow — точка локтя)
///   FBX "Left Elbow" = предплечье  (GLB L_Wrist — запястье)
///   FBX "Left leg"   = бедро       (GLB L_UpperLeg)
///   FBX "Left Knee"  = голень      (GLB L_Knee)
/// </summary>
public static class RoxyBoneMap
{
    /// <summary>FBX-кость (мастер) -> GLB-кость (источник).</summary>
    public static readonly Dictionary<string, string> FbxToGlb = new Dictionary<string, string>
    {
        // осевой скелет
        { "Hips",  "Root_jnt_03_8" },
        { "Spine", "Spine_jnt_04_9" },
        { "Chest", "Spine1_jnt_05_10" },
        { "Neck",  "Neck_jnt_06_11" },
        { "Head",  "Head_jnt_07_12" },
        { "Jaw",   "Jaw_jnt_08_13" },

        // лицо
        { "Left EyeBall",       "L_Eye_jnt_011_17" },
        { "Right EyeBall",      "R_Eye_jnt_015_24" },
        { "Left Upper EyeLID",  "L_UpperEyelid_jnt_012_19" },
        { "Left Lower EyeLID",  "L_LowerEyelid_jnt_013_21" },
        { "Right Upper EyeLID", "R_UpperEyelid_jnt_016_26" },
        { "Right Lower EyeLID", "R_LowerEyelid_jnt_017_28" },

        // уши
        { "Left Ear",       "L_Ear_jnt_018_30" },
        { "Left Ear Ring",  "L_Earing_jnt_019_31" },
        { "Right Ear",      "R_Ear_jnt_021_35" },
        { "Right Ear Ring", "R_Earing_jnt_022_36" },

        // волосы
        { "Green Hair 1", "FrontHairA_jnt_024_40" },
        { "Green Hair 2", "FrontHairB_jnt_025_41" },
        { "Green Hair 3", "FrontHairC_jnt_026_42" },
        { "Green Hair 4", "FrontHairD_jnt_027_43" },
        { "Back Hair 1",  "HairB_jnt_028_45" },
        { "Back Hair 2",  "HairC_jnt_029_46" },
        { "Back Hair 3",  "HairD_jnt_030_47" },
        { "Back Hair 4",  "HairE_jnt_031_48" },

        // руки
        // ВАЖНО: сегменты должны совпадать по смыслу.
        //   FBX "Left Arm"  (плечо→локоть)  = GLB L_Shoulder (плечо→локоть)
        //   FBX "Left Elbow"(локоть→кисть)  = GLB L_Elbow    (локоть→кисть)
        //   FBX "Left Hand" (кисть→пальцы)  = GLB L_Wrist    (кисть→палец)
        // Ключица FBX "Left Shoulder" аналога в GLB не имеет — остаётся в rest.
        { "Left Arm",      "L_Shoulder_jnt_035_54" },
        { "Left Elbow",    "L_Elbow_jnt_036_55" },
        { "Left Hand",     "L_Wrist_jnt_037_56" },

        { "Right Arm",      "R_Shoulder_jnt_051_79" },
        { "Right Elbow",    "R_Elbow_jnt_052_80" },
        { "Right Hand",     "R_Wrist_jnt_053_81" },

        // пальцы (FBX три сегмента, GLB два)
        { "Left Pinky 1",  "L_PinkyA_jnt_039_59" },
        { "Left Pinky 2",  "L_PinkyB_jnt_040_60" },
        { "Left Middle 1", "L_MiddleA_jnt_041_62" },
        { "Left Middle 2", "L_MiddleB_jnt_042_63" },
        { "Left Index 1",  "L_IndexA_jnt_043_65" },
        { "Left Index 2",  "L_IndexB_jnt_044_66" },
        { "Left Thumb 1",  "L_ThumbA_jnt_045_68" },
        { "Left Thumb 2",  "L_ThumbB_jnt_046_69" },
        { "Left Ring 1",   "L_MiddleA_jnt_041_62" },
        { "Left Ring 2",   "L_MiddleB_jnt_042_63" },

        { "Right Pinky 1",  "R_PinkyA_jnt_055_84" },
        { "Right Pinky 2",  "R_PinkyB_jnt_056_85" },
        { "Right Middle 1", "R_MiddleA_jnt_057_87" },
        { "Right Middle 2", "R_MiddleB_jnt_058_88" },
        { "Right Index 1",  "R_IndexA_jnt_059_90" },
        { "Right Index 2",  "R_IndexB_jnt_060_91" },
        { "Right Thumb 1",  "R_ThumbA_jnt_061_93" },
        { "Right Thumb 2",  "R_ThumbB_jnt_062_94" },
        { "Right Ring 1",   "R_MiddleA_jnt_057_87" },
        { "Right Ring 2",   "R_MiddleB_jnt_058_88" },

        // ноги
        { "Left leg",   "L_UpperLeg_jnt_066_102" },
        { "Left Knee",  "L_Knee_jnt_067_103" },
        { "Left Foot",  "L_Ankle_jnt_068_104" },
        { "Left Toe",   "L_Toe_jnt_069_105" },

        { "Right leg",  "R_UpperLeg_jnt_072_111" },
        { "Right Knee", "R_Knee_jnt_073_112" },
        { "Right Foot", "R_Ankle_jnt_074_113" },
        { "Right Toe",  "R_Toe_jnt_075_114" },

        // хвост
        { "Tail 1", "TailBase_jnt_079_122" },
        { "Tail 2", "TailB_jnt_080_123" },
        { "Tail 3", "TailC_jnt_081_124" },
        { "Tail 4", "TailD_jnt_082_125" },
        { "Tail 5", "TailE_jnt_083_126" },
            { "TipA", "TailF_jnt_084_127" },
            { "TipB", "TailEND_jnt_085_128" },
    };

    /// <summary>
    /// Кости, которые есть только в GLB. Переносятся на FBX, чтобы
    /// сохранить полную анатомию: jiggle-цепочки, кончики ушей,
    /// наплечники, кончик хвоста, концевые фаланги.
    /// Значение — имя родительской кости (в FBX или ранее перенесённой).
    /// </summary>
    public static readonly Dictionary<string, string> GlbExtraBones =
        new Dictionary<string, string>
    {
        // челюсть
        { "Jaw_Jiggle_jnt_09_14",              "Jaw" },
        { "Jaw_Jiggle_jnt_end_092_15",         "Jaw_Jiggle_jnt_09_14" },

        // глазные корни
        { "L_EyeALL_jnt_010_16",               "Head" },
        { "L_Eye_jnt_end_093_18",              "L_EyeALL_jnt_010_16" },
        { "R_EyeALL_jnt_014_23",               "Head" },
        { "R_Eye_jnt_end_096_25",              "R_EyeALL_jnt_014_23" },

        // веки, концы
        { "L_UpperEyelid_jnt_end_094_20",      "Left Upper EyeLID" },
        { "L_LowerEyelid_jnt_end_095_22",      "Left Lower EyeLID" },
        { "R_UpperEyelid_jnt_end_097_27",      "Right Upper EyeLID" },
        { "R_LowerEyelid_jnt_end_098_29",      "Right Lower EyeLID" },

        // уши
        { "L_EarEND_jnt_020_33",               "Left Ear" },
        { "L_EarEND_jnt_end_0100_34",          "L_EarEND_jnt_020_33" },
        { "R_EarEND_jnt_023_38",               "Right Ear" },
        { "R_EarEND_jnt_end_0102_39",          "R_EarEND_jnt_023_38" },
        { "L_Earing_jnt_end_099_32",           "Left Ear Ring" },
        { "R_Earing_jnt_end_0101_37",          "Right Ear Ring" },

        // волосы, концы
        { "FrontHairD_jnt_end_0103_44",        "Green Hair 4" },
        { "HairEND_jnt_032_49",                "Back Hair 4" },
        { "HairEND_jnt_end_0104_50",           "HairEND_jnt_032_49" },

        // лицо, jiggle
        { "HeadMiddle_Jiggle_jnt_033_51",      "Head" },
        { "Snout_Jiggle_jnt_034_52",           "HeadMiddle_Jiggle_jnt_033_51" },
        { "Snout_Jiggle_jnt_end_0105_53",      "Snout_Jiggle_jnt_034_52" },

        // наплечники
        { "L_ShoulderPad_jnt_049_75",          "Chest" },
        { "L_ShoulderPad_jnt_end_0113_76",     "L_ShoulderPad_jnt_049_75" },
        { "R_ShoulderPad_jnt_050_77",          "Chest" },
        { "R_ShoulderPad_jnt_end_0114_78",     "R_ShoulderPad_jnt_050_77" },

        // jiggle-цепочки
        { "L_Shoulder_Jiggle_jnt_048_73",      "Left Shoulder" },
        { "L_Shoulder_Jiggle_jnt_end_0112_74", "L_Shoulder_Jiggle_jnt_048_73" },
        { "R_Shoulder_Jiggle_jnt_064_98",      "Right Shoulder" },
        { "R_Shoulder_Jiggle_jnt_end_0119_99", "R_Shoulder_Jiggle_jnt_064_98" },
        { "L_Elbow_Jiggle_jnt_047_71",         "Left Arm" },
        { "L_Elbow_Jiggle_jnt_end_0111_72",    "L_Elbow_Jiggle_jnt_047_71" },
        { "R_Elbow_Jiggle_jnt_063_96",         "Right Arm" },
        { "R_Elbow_Jiggle_jnt_end_0118_97",    "R_Elbow_Jiggle_jnt_063_96" },
        { "Spine1_Jiggle_jnt_065_100",         "Chest" },
        { "Spine1_Jiggle_jnt_end_0120_101",    "Spine1_Jiggle_jnt_065_100" },
        { "L_UpperLeg_Jiggle_jnt_071_109",     "Left leg" },
        { "L_UpperLeg_Jiggle_jnt_end_0123_110","L_UpperLeg_Jiggle_jnt_071_109" },
        { "R_UpperLeg_Jiggle_jnt_077_118",     "Right leg" },
        { "R_UpperLeg_Jiggle_jnt_end_0126_119","R_UpperLeg_Jiggle_jnt_077_118" },
        { "L_Knee_Jiggle_jnt_070_107",         "Left Knee" },
        { "L_Knee_Jiggle_jnt_end_0122_108",    "L_Knee_Jiggle_jnt_070_107" },
        { "R_Knee_Jiggle_jnt_076_116",         "Right Knee" },
        { "R_Knee_Jiggle_jnt_end_0125_117",    "R_Knee_Jiggle_jnt_076_116" },
        { "Root_Jiggle_jnt_078_120",           "Hips" },
        { "Root_Jiggle_jnt_end_0127_121",      "Root_Jiggle_jnt_078_120" },

        // хвост
        { "TailF_jnt_084_127",                 "Tail 5" },
        { "TailEND_jnt_085_128",               "TailF_jnt_084_127" },
        { "TailEND_jnt_end_0128_129",          "TailEND_jnt_085_128" },

        // концевые фаланги
        { "L_PinkyB_jnt_end_0107_61",          "Left Pinky 2" },
        { "L_MiddleB_jnt_end_0108_64",         "Left Middle 2" },
        { "L_IndexB_jnt_end_0109_67",          "Left Index 2" },
        { "L_ThumbB_jnt_end_0110_70",          "Left Thumb 2" },
        { "R_PinkyB_jnt_end_0116_86",          "Right Pinky 2" },
        { "R_MiddleB_jnt_end_0117_89",         "Right Middle 2" },
        { "R_IndexB_jnt_end_00_92",            "Right Index 2" },
        { "R_ThumbB_jnt_end_01_95",            "Right Thumb 2" },

        // стопы, концы
        { "L_Toe_jnt_end_0121_106",            "Left Toe" },
        { "R_Toe_jnt_end_0124_115",            "Right Toe" },
    };

    /// <summary>Управляющие кости GLB — не анатомия, не переносятся.</summary>
    public static readonly string[] SkipPrefixes =
    {
        "GLTF_created_0_rootJoint", "_rootJoint_6", "C_World_jnt_02_7",
        "World_Prop_jnt", "Jumpscare_jnt",
        "L_AnkleIK_tracking_jnt", "R_AnkleIK_tracking_jnt",
        "L_Knee_PV__tracking_jnt", "R_Knee_PV__tracking_jnt",
    };

    /// <summary>Совместимость с более ранним кодом: список игровых костей.</summary>
    public static string[] GameOnlyBones
    {
        get
        {
            var arr = new string[GlbExtraBones.Count];
            GlbExtraBones.Keys.CopyTo(arr, 0);
            return arr;
        }
    }
}
