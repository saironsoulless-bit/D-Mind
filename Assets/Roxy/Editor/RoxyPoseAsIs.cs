// RoxyPoseAsIs.cs (Editor) — поза КАК ЕСТЬ, без TeleportRoot.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyPoseAsIs
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        var head = GameObject.Find("Head_jnt_06");
        var toeL = GameObject.Find("L_Toe_jnt_057");
        var toeR = GameObject.Find("R_Toe_jnt_061");
        if (root == null || head == null || toeL == null) { Debug.Log("AsIs: нет костей"); EditorApplication.Exit(1); return; }

        Debug.Log($"AsIs: корень pos={root.transform.position} rot={root.transform.rotation.eulerAngles}");
        Debug.Log($"AsIs: голова Y={head.transform.position.y:F3}");
        Debug.Log($"AsIs: стопаL Y={toeL.transform.position.y:F3} стопаR Y={(toeR != null ? toeR.transform.position.y : 0f):F3}");

        float dh = head.transform.position.y - (toeL.transform.position.y + (toeR != null ? toeR.transform.position.y : toeL.transform.position.y)) * 0.5f;
        Debug.Log($"AsIs: голова-стопа = {dh:F3} м → " +
                  (dh > 1.0f ? "СТОИТ ВЕРТИКАЛЬНО ✓" : dh > 0.3f ? "ПОЛУСОГНУТА" : "ЛЕЖИТ ✗"));

        // самый низкий коллайдер — насколько глубоко в полу
        float lowest = float.MaxValue;
        foreach (var c in root.GetComponentsInChildren<Collider>())
            if (c != null && c.bounds.min.y < lowest) lowest = c.bounds.min.y;
        Debug.Log($"AsIs: низ коллайдеров Y={lowest:F3} (0 = на полу, <0 = в полу)");

        EditorApplication.Exit(0);
    }
}