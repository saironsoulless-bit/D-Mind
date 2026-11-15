// HumanROM.cs — АНАТОМИЧЕСКИЕ ДИАПАЗОНЫ ДВИЖЕНИЯ (градусы).
// Источник: American Academy of Orthopaedic Surgeons (AAOS) normative ROM:
//   https://www.physio-pedia.com/Range_of_Motion_Normative_Values
//   https://cdn-links.lww.com/permalink/prsgo/b/prsgo_8_6_2020_04_17_hendriks_gox-d-20-00155r2_sdc1.pdf
//
// Структура: для сустава задаются ТРИ движения —
//   flex  : сгибание/разгибание (сагиттальная плоскость)  [−назад, +вперёд]
//   side  : отведение/приведение (фронтальная)            [−внутрь, +наружу]
//   twist : скрутка (ротация)                             [−внутрь, +наружу]
using UnityEngine;

public static class HumanROM
{
    public struct Rom
    {
        public float flexLo, flexHi;   // сгибание
        public float sideLo, sideHi;   // вбок
        public float twistLo, twistHi; // скрутка
    }

    public static Rom Get(string n)
    {
        var r = new Rom();

        // ── ШЕЯ: сгиб 45, разгиб 45, поворот 60, наклон 45 ───────────────
        if (n.StartsWith("Neck"))
        {
            r.flexLo = -45f; r.flexHi = 45f;
            r.sideLo = -45f; r.sideHi = 45f;
            r.twistLo = -60f; r.twistHi = 60f;
            return r;
        }
        // ── ГОЛОВА (затылочно-атлантный): меньше шеи ──────────────────────
        if (n.StartsWith("Head"))
        {
            r.flexLo = -25f; r.flexHi = 25f;
            r.sideLo = -20f; r.sideHi = 20f;
            r.twistLo = -25f; r.twistHi = 25f;
            return r;
        }
        // ── ЧЕЛЮСТЬ: открывание 45, боковых почти нет ────────────────────
        if (n.Contains("Jaw_jnt"))
        {
            r.flexLo = -45f; r.flexHi = 5f;
            r.sideLo = -8f; r.sideHi = 8f;
            r.twistLo = -5f; r.twistHi = 5f;
            return r;
        }

        // ── ПЛЕЧО: сгиб 180, разгиб 60, отведение 180, приведение 40 ─────
        if (n.Contains("Shoulder_jnt") && !n.Contains("Pad"))
        {
            r.flexLo = -60f; r.flexHi = 180f;
            r.sideLo = -40f; r.sideHi = 180f;
            r.twistLo = -70f; r.twistHi = 90f;
            return r;
        }
        // ── ЛОКОТЬ: сгиб 150, разгиб 0 ───────────────────────────────────
        if (n.Contains("Elbow_jnt"))
        {
            r.flexLo = -150f; r.flexHi = 0f;
            r.sideLo = -8f; r.sideHi = 8f;
            r.twistLo = -8f; r.twistHi = 8f;
            return r;
        }
        // ── КИСТЬ: сгиб 80, разгиб 70, отклонение 20/30, пронация 80 ─────
        if (n.Contains("Wrist"))
        {
            r.flexLo = -80f; r.flexHi = 70f;
            r.sideLo = -30f; r.sideHi = 20f;
            r.twistLo = -80f; r.twistHi = 80f;
            return r;
        }
        // ── ПАЛЬЦЫ РУК: MCP 80, PIP 90, DIP 65 ───────────────────────────
        if (n.Contains("Pinky") || n.Contains("Middle") || n.Contains("Index"))
        {
            r.flexLo = -90f; r.flexHi = 20f;
            r.sideLo = -15f; r.sideHi = 15f;
            r.twistLo = -10f; r.twistHi = 10f;
            return r;
        }
        if (n.Contains("Thumb"))
        {
            r.flexLo = -80f; r.flexHi = 30f;
            r.sideLo = -60f; r.sideHi = 60f;
            r.twistLo = -20f; r.twistHi = 20f;
            return r;
        }

        // ── БЕДРО: сгиб 120, разгиб 20, отведение 40, приведение 20, рот.45
        if (n.Contains("UpperLeg"))
        {
            r.flexLo = -20f; r.flexHi = 120f;
            r.sideLo = -20f; r.sideHi = 40f;
            r.twistLo = -45f; r.twistHi = 45f;
            return r;
        }
        // ── КОЛЕНО: сгиб 135, разгиб 0 ───────────────────────────────────
        if (n.Contains("Knee_jnt"))
        {
            r.flexLo = -135f; r.flexHi = 0f;
            r.sideLo = -5f; r.sideHi = 5f;
            r.twistLo = -5f; r.twistHi = 5f;
            return r;
        }
        // ── ГОЛЕНОСТОП: подошвенное 50, тыльное 20, инв/эвер 20/10 ───────
        if (n.Contains("Ankle_jnt"))
        {
            r.flexLo = -50f; r.flexHi = 20f;
            r.sideLo = -20f; r.sideHi = 10f;
            r.twistLo = -10f; r.twistHi = 10f;
            return r;
        }
        // ── ПАЛЕЦ СТОПЫ: разгиб 70, сгиб 45 ──────────────────────────────
        if (n.Contains("Toe_jnt"))
        {
            r.flexLo = -45f; r.flexHi = 70f;
            r.sideLo = -8f; r.sideHi = 8f;
            r.twistLo = -5f; r.twistHi = 5f;
            return r;
        }

        // ── ПОЗВОНОЧНИК: поясница сгиб 60/разгиб 25, поворот 45, наклон 25
        if (n.StartsWith("Spine_jnt"))
        {
            r.flexLo = -25f; r.flexHi = 60f;
            r.sideLo = -25f; r.sideHi = 25f;
            r.twistLo = -45f; r.twistHi = 45f;
            return r;
        }
        if (n.StartsWith("Spine1"))
        {
            r.flexLo = -25f; r.flexHi = 45f;
            r.sideLo = -20f; r.sideHi = 20f;
            r.twistLo = -35f; r.twistHi = 35f;
            return r;
        }

        // ── ХВОСТ (у Роксаны — аналог хвоста, подвижный) ─────────────────
        if (n.Contains("Tail"))
        {
            r.flexLo = -50f; r.flexHi = 50f;
            r.sideLo = -50f; r.sideHi = 50f;
            r.twistLo = -30f; r.twistHi = 30f;
            return r;
        }

        // ── ПРОЧЕЕ: глаза, веки, уши, волосы — очень узко ────────────────
        r.flexLo = -15f; r.flexHi = 15f;
        r.sideLo = -15f; r.sideHi = 15f;
        r.twistLo = -10f; r.twistHi = 10f;
        return r;
    }
}