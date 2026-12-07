using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// ЭТАЛОННАЯ ПОХОДКА ROXY: загрузчик траекторий из CSV.
///
/// Траектории извлечены из родных анимаций Roxy (RoxyAnimCurves):
///   O_Roxy_Walk_LOOP_RIG_Glamrock_Roxy.csv — 369 кадров
///   O_Roxy_Run_LOOP_RIG_Glamrock_Roxy.csv  — 142 кадра
///
/// Формат: frame,time,<сустав>_fwd,<сустав>_side,...
/// Углы — поворот ОТ ПОЗЫ ПОКОЯ (кадр 0), то есть ровно та величина,
/// которую ждёт ConfigurableJoint.targetRotation.
///
/// Зачем: чтобы сеть учила походку Roxy, а не изобретала свою. Награда за
/// совпадение с эталоном + существующая награда за ЦМ. Это BC-подобный
/// подход без ML-Agents: эталон задаёт ЦЕЛЬ, а не готовые углы моторов —
/// силу по-прежнему выбирает только сеть.
/// </summary>
public class RoxyGait
{
    public string Name;
    public string[] Joints;          // имена моторных суставов в порядке столбцов
    public float[] Times;            // время кадра
    public float[,] Fwd;             // [кадр, сустав]
    public float[,] Side;            // [кадр, сустав]
    public float Duration => Times != null && Times.Length > 0 ? Times[Times.Length - 1] : 0f;
    public int FrameCount => Times != null ? Times.Length : 0;

    /// <summary>Загрузить траекторию из CSV. Возвращает null, если файл не годен.</summary>
    public static RoxyGait Load(string path)
    {
        if (!File.Exists(path)) return null;

        var lines = File.ReadAllLines(path);
        if (lines.Length < 3) return null;

        // заголовок: frame,time,Left leg_fwd,Left leg_side,...
        // РАЗДЕЛИТЕЛЬ ТОЧКА С ЗАПЯТОЙ, а не запятая: в числах
        // запятая — десятичный знак, и файл с запятыми нечитаем.
        var head = lines[0].Split(';');
        if (head.Length < 4) return null;

        var joints = new List<string>();
        for (int i = 2; i + 1 < head.Length; i += 2)
        {
            string h = head[i].Trim();
            if (h.EndsWith("_fwd")) joints.Add(h.Substring(0, h.Length - 4));
        }
        if (joints.Count == 0) return null;

        int n = lines.Length - 1;
        var times = new float[n];
        var fwd = new float[n, joints.Count];
        var side = new float[n, joints.Count];

        int row = 0;
        for (int li = 1; li < lines.Length; li++)
        {
            var s = lines[li].Split(';');
            if (s.Length < 3) continue;

            if (!float.TryParse(s[1], NumberStyles.Float, CultureInfo.InvariantCulture, out times[row]))
                continue;

            for (int j = 0; j < joints.Count; j++)
            {
                int ci = 2 + j * 2;
                if (ci + 1 >= s.Length) break;
                float.TryParse(s[ci], NumberStyles.Float, CultureInfo.InvariantCulture, out fwd[row, j]);
                float.TryParse(s[ci + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out side[row, j]);
            }
            row++;
        }

        if (row < 2) return null;

        return new RoxyGait
        {
            Name = Path.GetFileNameWithoutExtension(path),
            Joints = joints.ToArray(),
            Times = times,
            Fwd = fwd,
            Side = side,
        };
    }

    /// <summary>Значения эталона в момент t (линейная интерполяция, цикл по кругу).</summary>
    public void Sample(float t, out float[] fwd, out float[] side)
    {
        int nj = Joints.Length;
        fwd = new float[nj];
        side = new float[nj];
        if (nj == 0 || FrameCount == 0) return;

        float dur = Duration;
        if (dur <= 0.01f) return;

        // по кругу: походка циклическая
        t = Mathf.Repeat(t, dur);

        int i = 0;
        while (i < FrameCount - 1 && Times[i + 1] < t) i++;
        int i2 = Mathf.Min(i + 1, FrameCount - 1);

        float span = Times[i2] - Times[i];
        float u = span > 1e-5f ? Mathf.Clamp01((t - Times[i]) / span) : 0f;

        for (int j = 0; j < nj; j++)
        {
            fwd[j] = Mathf.Lerp(Fwd[i, j], Fwd[i2, j], u);
            side[j] = Mathf.Lerp(Side[i, j], Side[i2, j], u);
        }
    }

    /// <summary>Индекс сустава по имени моторного сустава, -1 если нет.</summary>
    public int IndexOf(string motorJoint)
    {
        for (int j = 0; j < Joints.Length; j++)
            if (Joints[j] == motorJoint) return j;
        return -1;
    }
}