using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// ТЕСТЫ WALK-РЕФЕРЕНСА (как (а)-(б) RAN 22):
///  (а) клип читается из файла (CSV), длина/цикл/движение;
///  (б) зеркало: L<->R, Y/Z инвертируются, X сохраняется.
/// </summary>
public static class RoxyWalkClipTests
{
    const string Out = @"C:\SAIRON\RoxyBase\Docs\walk_clip_tests.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[WALK] " + s); }

    public static void Run()
    {
        R.Clear();
        L("# ТЕСТЫ WALK-РЕФЕРЕНСА (R_Walking.anim -> локальные углы) " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("");
        // --- (а) 13 суставов ---
        L("=== (а) КЛИП: длина, цикл, движение (13 суставов) ===");
        L($"RoxyWalkClip: {RoxyWalkClip.LengthSec} с, {RoxyWalkClip.Fps} к/с, кадров {RoxyWalkClip.Frames}");
        float dLoop = 0f, ampMax = 0f, movingJoints = 0f;
        for (int j = 0; j < 13; j++)
        {
            float aMax = 0f;
            for (int a = 0; a < 3; a++)
            {
                float mn = 999f, lmx = -999f;
                for (int f = 0; f < RoxyWalkClip.Frames; f++) { float v = RoxyWalkClip.Frame(f)[j][a]; if (v < mn) mn = v; if (v > lmx) lmx = v; }
                aMax = Mathf.Max(aMax, Mathf.Rad2Deg * (lmx - mn));
                dLoop = Mathf.Max(dLoop, Mathf.Abs(RoxyWalkClip.Frame(0)[j][a] - RoxyWalkClip.Frame(RoxyWalkClip.Frames - 1)[j][a]));
            }
            if (aMax > 5f) movingJoints++;
            ampMax = Mathf.Max(ampMax, aMax);
        }
        L($"|f0 - fLast| = {dLoop:F6} рад -> {(dLoop < 1e-6f ? "цикл замкнут OK" : "FAIL")}");
        L($"макс амплитуда {ampMax:F1} град, суставов с движением >5°: {movingJoints:F0}/13 -> {(ampMax > 10f ? "клип не статичен, OK" : "FAIL")}");
        L("");

        // --- (а) ноги ---
        L("=== (а) НОГИ (8 суставов) ===");
        L($"RoxyWalkLegsClip: {RoxyWalkLegsClip.LengthSec} с, {RoxyWalkLegsClip.Fps} к/с, кадров {RoxyWalkLegsClip.Frames}");
        float dLoopL = 0f;
        for (int j = 0; j < 8; j++)
        {
            float aMax = 0f;
            for (int a = 0; a < 3; a++)
            {
                float mn = 999f, lmx2 = -999f;
                for (int f = 0; f < RoxyWalkLegsClip.Frames; f++) { float v = RoxyWalkLegsClip.Frame(f)[j][a]; if (v < mn) mn = v; if (v > lmx2) lmx2 = v; }
                aMax = Mathf.Max(aMax, Mathf.Rad2Deg * (lmx2 - mn));
                dLoopL = Mathf.Max(dLoopL, Mathf.Abs(RoxyWalkLegsClip.Frame(0)[j][a] - RoxyWalkLegsClip.Frame(RoxyWalkLegsClip.Frames - 1)[j][a]));
            }
            L($"  {RoxyWalkLegsClip.Joints[j],-11} амплитуда {aMax:F1} град");
        }
        L($"|f0 - fLast| (ноги) = {dLoopL:F6} -> {(dLoopL < 1e-6f ? "цикл замкнут OK" : "FAIL")}");
        L("");

        // --- (б) зеркало ---
        L("=== (б) ЗЕРКАЛО (ноги): L<->R, Y/Z инвертируются, X сохраняется ===");
        float mx = 0f, my = 0f, mz = 0f;
        int[] map = { 1, 0, 3, 2, 5, 4, 7, 6 };
        for (int f = 0; f < RoxyWalkLegsClip.Frames; f++)
        {
            var src = RoxyWalkLegsClip.Frame(f); var mir = RoxyWalkLegsClip.MirrorFrame(f);
            for (int i = 0; i < 8; i++)
            {
                mx = Mathf.Max(mx, Mathf.Abs(mir[i][0] - src[map[i]][0]));
                my = Mathf.Max(my, Mathf.Abs(mir[i][1] + src[map[i]][1]));
                mz = Mathf.Max(mz, Mathf.Abs(mir[i][2] + src[map[i]][2]));
            }
        }
        L($"X сохраняется max|d|={mx:F6}; Y инвертируется max|mir+src|={my:F6}; Z инвертируется max|mir+src|={mz:F6}");
        L($"ВЫВОД: {((mx < 1e-6f && my < 1e-6f && mz < 1e-6f) ? "OK — зеркало корректно (вертикаль не искажена)" : "FAIL")}");
        L("");

        // --- (в) сверка CSV с C# данными (файл = то, что зашито) ---
        L("=== (в) CSV <-> C# ===");
        string[] csv = File.ReadAllLines(@"C:\SAIRON\RoxyBase\Docs\walk_clip.csv");
        L($"walk_clip.csv строк: {csv.Length} (заголовок + кадры) -> {(csv.Length == RoxyWalkClip.Frames + 1 ? "OK" : "FAIL")}");
        string[] csvL = File.ReadAllLines(@"C:\SAIRON\RoxyBase\Docs\walk_clip_legs.csv");
        L($"walk_clip_legs.csv строк: {csvL.Length} -> {(csvL.Length == RoxyWalkLegsClip.Frames + 1 ? "OK" : "FAIL")}");
        // сверка одного значения: кадр 7, Left leg X
        var p = csvL[8].Split(',');
        float csvVal = float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture);
        float csVal = RoxyWalkLegsClip.Frame(7)[0][0];
        L($"кадр 7 Left leg X: CSV={csvVal:F5} C#={csVal:F5} -> {(Mathf.Abs(csvVal - csVal) < 1e-4f ? "OK" : "FAIL")}");
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        UnityEditor.EditorApplication.Exit(0);
    }
}
