// RoxyPlayerProbe.cs — пишет в лог, реально ли гнутся суставы В ПЛЕЕРЕ.
using UnityEngine;

public class RoxyPlayerProbe : MonoBehaviour
{
    float logTimer;
    Transform root, kneeL, elbowL, head;
    ArticulationBody kneeAB, elbowAB;

    void Start()
    {
        root = GameObject.Find("Root_jnt_02")?.transform;
        kneeL = GameObject.Find("L_Knee_jnt_055")?.transform;
        elbowL = GameObject.Find("L_Elbow_jnt_029")?.transform;
        head = GameObject.Find("Head_jnt_06")?.transform;
        kneeAB = kneeL?.GetComponent<ArticulationBody>();
        elbowAB = elbowL?.GetComponent<ArticulationBody>();

        Debug.Log($"Probe: root={(root != null)} knee={(kneeL != null)} elbow={(elbowL != null)} head={(head != null)}");
        if (kneeAB != null)
            Debug.Log($"Probe: knee stiff={kneeAB.xDrive.stiffness} tgt={kneeAB.xDrive.target} " +
                      $"lim=[{kneeAB.xDrive.lowerLimit:F0};{kneeAB.xDrive.upperLimit:F0}]");
        if (elbowAB != null)
            Debug.Log($"Probe: elbow stiff={elbowAB.xDrive.stiffness} tgt={elbowAB.xDrive.target} " +
                      $"lim=[{elbowAB.xDrive.lowerLimit:F0};{elbowAB.xDrive.upperLimit:F0}]");
    }

    void FixedUpdate()
    {
        logTimer += Time.fixedDeltaTime;
        if (logTimer < 0.5f) return;
        logTimer = 0f;

        if (root == null) return;
        string kq = kneeAB != null ? (kneeAB.jointPosition.dofCount > 0 ? (kneeAB.jointPosition[0] * Mathf.Rad2Deg).ToString("F1") : "-") : "-";
        string eq = elbowAB != null ? (elbowAB.jointPosition.dofCount > 0 ? (elbowAB.jointPosition[0] * Mathf.Rad2Deg).ToString("F1") : "-") : "-";

        Debug.Log($"Probe: t={Time.time:F1}s rootY={root.position.y:F2} rootUp={root.up.y:F2} " +
                  $"headY={(head != null ? head.position.y : 0f):F2} " +
                  $"kneeQ={kq}° kneeStiff={(kneeAB != null ? kneeAB.xDrive.stiffness : 0):F0} " +
                  $"elbowQ={eq}° elbowStiff={(elbowAB != null ? elbowAB.xDrive.stiffness : 0):F0}");
    }
}