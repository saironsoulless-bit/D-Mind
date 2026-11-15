// HumanLimits.cs — анатомические диапазоны движения человека (градусы).
// Источник: стандартные клинические диапазоны (AAOS / normal ROM).
// X = сгибание/разгибание, Y = скрутка (rotation), Z = отведение (abduction).
using UnityEngine;

public static class HumanLimits
{
    public struct Range { public float lo, hi; public Range(float l, float h) { lo = l; hi = h; } }

    // Возвращает (X, Y, Z) диапазоны для кости по её имени.
    public static void Get(string n, out Range x, out Range y, out Range z)
    {
        // ── ПОЗВОНОЧНИК ──────────────────────────────────────────────
        // поясница: сгибание 60°, разгибание 25°, наклон 25°, поворот 45°
        if (n.StartsWith("Spine_jnt"))
        {
            x = new Range(-25f, 60f); y = new Range(-45f, 45f); z = new Range(-25f, 25f); return;
        }
        // грудной: сгибание 45°, разгибание 25°, наклон 20°, поворот 35°
        if (n.StartsWith("Spine1"))
        {
            x = new Range(-25f, 45f); y = new Range(-35f, 35f); z = new Range(-20f, 20f); return;
        }

        // ── ШЕЯ И ГОЛОВА ────────────────────────────────────────────
        // сгибание 45°, разгибание 45°, поворот 60°, наклон 45°
        if (n.StartsWith("Neck"))
        {
            x = new Range(-45f, 45f); y = new Range(-60f, 60f); z = new Range(-45f, 45f); return;
        }
        if (n.StartsWith("Head"))
        {
            x = new Range(-30f, 30f); y = new Range(-45f, 45f); z = new Range(-30f, 30f); return;
        }

        // ── ЧЕЛЮСТЬ ─────────────────────────────────────────────────
        // открывание ~45°
        if (n.Contains("Jaw_jnt")) { x = new Range(-45f, 5f); y = new Range(-5f, 5f); z = new Range(-5f, 5f); return; }

        // ── РУКИ ────────────────────────────────────────────────────
        // плечо: сгибание 180°, разгибание 60°, отведение 180°, поворот 90°
        if (n.Contains("Shoulder_jnt"))
        {
            x = new Range(-60f, 170f); y = new Range(-90f, 90f); z = new Range(-170f, 170f); return;
        }
        // локоть: сгибание 150°, переразгибание 5°
        if (n.Contains("Elbow_jnt")) { x = new Range(-150f, 5f); y = new Range(-80f, 80f); z = new Range(-10f, 10f); return; }
        // запястье: сгибание 80°, разгибание 70°, отклонение 30°
        if (n.Contains("Wrist"))
        {
            x = new Range(-80f, 70f); y = new Range(-30f, 30f); z = new Range(-30f, 30f); return;
        }
        // пальцы: пястно-фаланговый 90°, межфаланговые 100°
        if (n.Contains("Pinky") || n.Contains("Middle") || n.Contains("Index"))
        {
            x = new Range(-95f, 20f); y = new Range(-15f, 15f); z = new Range(-20f, 20f); return;
        }
        if (n.Contains("Thumb")) { x = new Range(-90f, 30f); y = new Range(-40f, 40f); z = new Range(-40f, 40f); return; }

        // ── НОГИ ────────────────────────────────────────────────────
        // бедро: сгибание 120°, разгибание 30°, отведение 45°, поворот 45°
        if (n.Contains("UpperLeg"))
        {
            x = new Range(-30f, 120f); y = new Range(-45f, 45f); z = new Range(-45f, 45f); return;
        }
        // колено: сгибание 140°, переразгибание 5°
        if (n.Contains("Knee_jnt")) { x = new Range(-140f, 5f); y = new Range(-10f, 10f); z = new Range(-10f, 10f); return; }
        // голеностоп: тыльное 20°, подошвенное 50°, инверсия/эверсия 35°
        if (n.Contains("Ankle_jnt")) { x = new Range(-50f, 20f); y = new Range(-35f, 35f); z = new Range(-35f, 35f); return; }
        // пальцы стопы: разгибание 60°
        if (n.Contains("Toe_jnt")) { x = new Range(-40f, 60f); y = new Range(-10f, 10f); z = new Range(-10f, 10f); return; }

        // ── ХВОСТ ───────────────────────────────────────────────────
        if (n.Contains("Tail")) { x = new Range(-50f, 50f); y = new Range(-50f, 50f); z = new Range(-50f, 50f); return; }

        // ── ПРОЧЕЕ (глаза, веки, уши, волосы) ───────────────────────
        x = new Range(-20f, 20f); y = new Range(-20f, 20f); z = new Range(-20f, 20f);
    }
}