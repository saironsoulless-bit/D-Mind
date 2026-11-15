// RoxyFallProbe.cs — пишет в лог: падает ли тело И вращаются ли суставы.
// Это прямой ответ на «падает статуей в T-позе»: если угол кости относительно
// родителя не меняется — сустав заблокирован, а не расслаблен.
using UnityEngine;

public class RoxyFallProbe : MonoBehaviour
{
    Transform root, knee, elbow;
    float t, y0;
    float knee0, elbow0;

    void Start()
    {
        root = GameObject.Find("Root_jnt_02")?.transform;
        knee = GameObject.Find("L_Knee_jnt_055")?.transform;
        elbow = GameObject.Find("L_Elbow_jnt_029")?.transform;
        if (root != null) y0 = root.position.y;
        if (knee != null && knee.parent != null) knee0 = Quaternion.Angle(knee.rotation, knee.parent.rotation);
        if (elbow != null && elbow.parent != null) elbow0 = Quaternion.Angle(elbow.rotation, elbow.parent.rotation);

        var kneeAB = knee != null ? knee.GetComponent<ArticulationBody>() : null;
        Debug.Log($"FP: старт тазY={(root != null ? y0 : -1):F3} " +
                  $"колено_угол0={knee0:F1}° локт_угол0={elbow0:F1}°");
        if (kneeAB != null)
            Debug.Log($"FP: колено stiff={kneeAB.xDrive.stiffness:F0} fl={kneeAB.xDrive.forceLimit:F0} " +
                      $"lim=[{kneeAB.xDrive.lowerLimit:F0};{kneeAB.xDrive.upperLimit:F0}] " +
                      $"locks: twist={kneeAB.twistLock} swingY={kneeAB.swingYLock} swingZ={kneeAB.swingZLock}");
    }

    void FixedUpdate()
    {
        t += Time.fixedDeltaTime;
        if (t < 0.5f) return;
        t = 0f;
        if (root == null) return;

        float ka = (knee != null && knee.parent != null) ? Quaternion.Angle(knee.rotation, knee.parent.rotation) : -1f;
        float ea = (elbow != null && elbow.parent != null) ? Quaternion.Angle(elbow.rotation, elbow.parent.rotation) : -1f;

        Debug.Log($"FP: t={Time.time:F1}s тазY={root.position.y:F3} upY={root.up.y:F2} " +
                  $"колено={ka:F0}°(было {knee0:F0}) локт={ea:F0}°(было {elbow0:F0})");
    }
}