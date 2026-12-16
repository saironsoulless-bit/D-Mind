"""
Единый маппинг костей Roxy: FBX (цель) <- GLB (источник).
Импортируется другими скриптами. Не запускает ничего сам.
"""

# Ключ: имя кости FBX. Значение: имя кости GLB (или None если пары нет).
BONE_MAP = {
    # --- осевой скелет ---
    "Hips":  "Root_jnt_03_8",
    "Spine": "Spine_jnt_04_9",
    "Chest": "Spine1_jnt_05_10",
    "Neck":  "Neck_jnt_06_11",
    "Head":  "Head_jnt_07_12",
    "Jaw":   "Jaw_jnt_08_13",

    # --- лицо ---
    "Left EyeBall":       "L_Eye_jnt_011_17",
    "Right EyeBall":      "R_Eye_jnt_015_24",
    "Left Upper EyeLID":  "L_UpperEyelid_jnt_012_19",
    "Left Lower EyeLID":  "L_LowerEyelid_jnt_013_21",
    "Right Upper EyeLID": "R_UpperEyelid_jnt_016_26",
    "Right Lower EyeLID": "R_LowerEyelid_jnt_017_28",

    # --- уши ---
    "Left Ear":       "L_Ear_jnt_018_30",
    "Left Ear Ring":  "L_Earing_jnt_019_31",
    "Right Ear":      "R_Ear_jnt_021_35",
    "Right Ear Ring": "R_Earing_jnt_022_36",

    # --- волосы ---
    "Green Hair 1": "FrontHairA_jnt_024_40",
    "Green Hair 2": "FrontHairB_jnt_025_41",
    "Green Hair 3": "FrontHairC_jnt_026_42",
    "Green Hair 4": "FrontHairD_jnt_027_43",
    "Back Hair 1":  "HairB_jnt_028_45",
    "Back Hair 2":  "HairC_jnt_029_46",
    "Back Hair 3":  "HairD_jnt_030_47",
    "Back Hair 4":  "HairE_jnt_031_48",

    # --- левая рука (имена FBX сдвинуты на сегмент) ---
    "Left Shoulder": "L_Shoulder_jnt_035_54",
    "Left Arm":      "L_Elbow_jnt_036_55",
    "Left Elbow":    "L_Wrist_jnt_037_56",
    "Left Hand":     "L_Prop_jnt_038_57",

    # --- правая рука ---
    "Right Shoulder": "R_Shoulder_jnt_051_79",
    "Right Arm":      "R_Elbow_jnt_052_80",
    "Right Elbow":    "R_Wrist_jnt_053_81",
    "Right Hand":     "R_Prop_jnt_054_82",

    # --- пальцы (FBX 3 сегмента, GLB 2) ---
    "Left Pinky 1":  "L_PinkyA_jnt_039_59",
    "Left Pinky 2":  "L_PinkyB_jnt_040_60",
    "Left Middle 1": "L_MiddleA_jnt_041_62",
    "Left Middle 2": "L_MiddleB_jnt_042_63",
    "Left Index 1":  "L_IndexA_jnt_043_65",
    "Left Index 2":  "L_IndexB_jnt_044_66",
    "Left Thumb 1":  "L_ThumbA_jnt_045_68",
    "Left Thumb 2":  "L_ThumbB_jnt_046_69",
    "Left Ring 1":   "L_MiddleA_jnt_041_62",
    "Left Ring 2":   "L_MiddleB_jnt_042_63",

    "Right Pinky 1":  "R_PinkyA_jnt_055_84",
    "Right Pinky 2":  "R_PinkyB_jnt_056_85",
    "Right Middle 1": "R_MiddleA_jnt_057_87",
    "Right Middle 2": "R_MiddleB_jnt_058_88",
    "Right Index 1":  "R_IndexA_jnt_059_90",
    "Right Index 2":  "R_IndexB_jnt_060_91",
    "Right Thumb 1":  "R_ThumbA_jnt_061_93",
    "Right Thumb 2":  "R_ThumbB_jnt_062_94",
    "Right Ring 1":   "R_MiddleA_jnt_057_87",
    "Right Ring 2":   "R_MiddleB_jnt_058_88",

    # --- ноги ---
    "Left leg":   "L_UpperLeg_jnt_066_102",
    "Left Knee":  "L_Knee_jnt_067_103",
    "Left Foot":  "L_Ankle_jnt_068_104",
    "Left Toe":   "L_Toe_jnt_069_105",

    "Right leg":  "R_UpperLeg_jnt_072_111",
    "Right Knee": "R_Knee_jnt_073_112",
    "Right Foot": "R_Ankle_jnt_074_113",
    "Right Toe":  "R_Toe_jnt_075_114",

    # --- хвост ---
    "Tail 1": "TailBase_jnt_079_122",
    "Tail 2": "TailB_jnt_080_123",
    "Tail 3": "TailC_jnt_081_124",
    "Tail 4": "TailD_jnt_082_125",
    "Tail 5": "TailE_jnt_083_126",
}

# Кости FBX, которым нужен пересчёт знака (разная ориентация rest-позы).
# Заполняется по результатам визуальной проверки.
FLIP_BONES = set()
