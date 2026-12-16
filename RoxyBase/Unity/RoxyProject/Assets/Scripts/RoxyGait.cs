using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// ЭТАЛОННАЯ ПОХОДКА ROXY: загрузчик траекторий из CSV.
///
/// Траектории извлечены из ЧЕЛОВЕЧЕСКИХ анимаций (RoxyAnimCurves):
///   H_Walking.csv    — 30 кадров, 1.00 с
///   H_Fast_Run.csv   — 15 кадров, 0.50 с
///
/// ВАЖНО ПРО ИСТОЧНИК (замер, указание заказчика):
///   Baked/     H_*  ЧЕЛОВЕЧЕСКИЕ  <- используем ЭТО
///   OldOnNew/  O_*  СТАРЫЕ ВОЛЧЬИ на новом скелете
///   WolfBaked/ W_*  волчьи
/// Волчья походка на двуногом скелете давала анатомически невозможные углы:
///   спина 19.4° при пределе ±10°, стопа 15.5° при ±15°, вне пределов 28.3%.
/// Человеческая: спина 3.3°, вне пределов 9.3%.
///
/// ФОРМАТ: frame;time;&lt;сустав&gt;_ang;...
/// Разделитель — ТОЧКА С ЗАПЯТОЙ: запятая в числах является десятичным
/// знаком, и файл с запятыми нечитаем (было: парсер читал 0 и 999 вместо
/// 0.966, и эталон был мусором 30 поколений обучения).
///
/// Угол — поворот ОТ ПОЗЫ ПОКОЯ вокруг ОСИ ШАРНИРА, то есть ровно та
/// величина, которую ограничивает ConfigurableJoint и которой управляет
/// RoxySpinalCord. Не мировые оси: у стопы ось (0,1,0), у колена (1,0,0),
/// и проекция на мировые right/forward давала невозможные требования.
/// </summary>
public class RoxyGait
{
    public string Name;
    public string[] Joints;          // имена моторных суставов в порядке столбцов
    public float[] Times;            // время кадра
    public float[,] Ang;             // [кадр, сустав] — угол вокруг оси шарнира

    public float Duration => Times != null && Times.Length > 0 ? Times[Times.Length - 1] : 0f;
    public int FrameCount => Times != null ? Times.Length : 0;

    /// <summary>Загрузить траекторию из CSV. Возвращает null, если файл не годен.</summary>
    public static RoxyGait Load(string path)
    {
        if (!File.Exists(path)) return null;

        var lines = File.ReadAllLines(path);
        if (lines.Length < 3) return null;

        var head = lines[0].Split(';');
        if (head.Length < 3) return null;

        // заголовок: frame;time;Spine_ang;Left leg_ang;...
        var joints = new List<string>();
        for (int i = 2; i < head.Length; i++)
        {
            string h = head[i].Trim();
            if (h.EndsWith("_ang")) joints.Add(h.Substring(0, h.Length - 4));
        }
        if (joints.Count == 0) return null;

        int n = lines.Length - 1;
        var times = new float[n];
        var ang = new float[n, joints.Count];

        int row = 0;
        for (int li = 1; li < lines.Length; li++)
        {
            var s = lines[li].Split(';');
            if (s.Length < 3) continue;

            if (!float.TryParse(s[1], NumberStyles.Float, CultureInfo.InvariantCulture, out times[row]))
                continue;

            for (int j = 0; j < joints.Count; j++)
            {
                int ci = 2 + j;
                if (ci >= s.Length) break;
                float.TryParse(s[ci], NumberStyles.Float, CultureInfo.InvariantCulture, out ang[row, j]);
            }
            row++;
        }

        if (row < 2) return null;

        return new RoxyGait
        {
            Name = Path.GetFileNameWithoutExtension(path),
            Joints = joints.ToArray(),
            Times = times,
            Ang = ang,
        };
    }

    /// <summary>Углы эталона в момент t (линейная интерполяция, цикл по кругу).</summary>
    public void Sample(float t, out float[] angles)
    {
        int nj = Joints.Length;
        angles = new float[nj];
        if (nj == 0 || FrameCount == 0) return;

        float dur = Duration;
        if (dur <= 0.01f) return;

        // походка циклическая
        t = Mathf.Repeat(t, dur);

        int i = 0;
        while (i < FrameCount - 1 && Times[i + 1] < t) i++;
        int i2 = Mathf.Min(i + 1, FrameCount - 1);

        float span = Times[i2] - Times[i];
        float u = span > 1e-5f ? Mathf.Clamp01((t - Times[i]) / span) : 0f;

        for (int j = 0; j < nj; j++)
            angles[j] = Mathf.Lerp(Ang[i, j], Ang[i2, j], u);
    }

    /// <summary>Индекс сустава по имени моторного сустава, -1 если нет.</summary>
    public int IndexOf(string motorJoint)
    {
        for (int j = 0; j < Joints.Length; j++)
            if (Joints[j] == motorJoint) return j;
        return -1;
    }
}