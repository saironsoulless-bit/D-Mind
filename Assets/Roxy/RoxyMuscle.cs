// RoxyMuscle.cs
// Одна «мышца» = ArticulationDrive на одной оси одного ArticulationBody.
// role определяет, как её использует RoxyStandingController:
//   "posture"    — держит угол покоя (квадрицепс, ягодичные, разгибатели спины, руки)
//   "anklePitch" — баланс вперёд-назад
//   "ankleRoll"  — баланс вбок
using UnityEngine;

public class RoxyMuscle : MonoBehaviour
{
    public string role = "posture";
    public ArticulationBody body;
    public ArticulationDriveAxis axis = ArticulationDriveAxis.X;
    public float stiffness = 40000f;
    public float damping = 500f;
    public float forceLimit = 2500f;
    public float restAngle;
    public float lower = -1.5f;
    public float upper = 1.5f;

    ArticulationDrive GetDrive()
    {
        switch (axis)
        {
            case ArticulationDriveAxis.Y: return body.yDrive;
            case ArticulationDriveAxis.Z: return body.zDrive;
            default: return body.xDrive;
        }
    }

    void SetDrive(ArticulationDrive d)
    {
        switch (axis)
        {
            case ArticulationDriveAxis.Y: body.yDrive = d; break;
            case ArticulationDriveAxis.Z: body.zDrive = d; break;
            default: body.xDrive = d; break;
        }
    }

    public void Apply()
    {
        if (body == null) return;
        // ВАЖНО: ArticulationDrive работает в ГРАДУСАХ, а не радианах.
        ArticulationDrive drive = GetDrive();
        drive.lowerLimit = lower * Mathf.Rad2Deg;
        drive.upperLimit = upper * Mathf.Rad2Deg;
        drive.stiffness = stiffness;
        drive.damping = damping;
        drive.forceLimit = forceLimit;
        SetDrive(drive);
        body.SetDriveTarget(axis, restAngle * Mathf.Rad2Deg);
    }

    public void SetTarget(float angleRad)
    {
        if (body == null) return;
        body.SetDriveTarget(axis, Mathf.Clamp(angleRad, lower, upper) * Mathf.Rad2Deg);
    }

    // ЧИСТЫЙ МОМЕНТ (аналог motor в MuJoCo). Позиционный серво на голеностопе
    // «катапультирует» тело: он поворачивает стопу, а не наклоняет корпус.
    public void SetTorque(float nm)
    {
        if (body == null) return;
        Vector3 v;
        switch (axis)
        {
            case ArticulationDriveAxis.Y: v = Vector3.up; break;
            case ArticulationDriveAxis.Z: v = Vector3.forward; break;
            default: v = Vector3.right; break;
        }
        body.AddRelativeTorque(v * nm);
    }

    // Отключить встроенный серво (для моментных мышц)
    public void DisableDrive()
    {
        if (body == null) return;
        ArticulationDrive d = GetDrive();
        d.stiffness = 0f;
        d.damping = 0f;
        d.forceLimit = 0f;
        SetDrive(d);
    }
}
