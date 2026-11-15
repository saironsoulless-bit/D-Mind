// RoxyFriction.cs (Editor) — какое трение реально у стоп и пола.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyFriction
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        var floor = GameObject.Find("Floor");

        var fc = floor.GetComponent<Collider>();
        Debug.Log($"Friction: пол материал={(fc != null ? (fc.sharedMaterial != null ? fc.sharedMaterial.name : "null") : "нет коллайдера")} "
                  + $"трение={(fc != null && fc.sharedMaterial != null ? fc.sharedMaterial.staticFriction : -1)}");

        foreach (var nm in new[] { "L_Ankle_jnt_056", "R_Ankle_jnt_060", "L_Toe_jnt_057", "R_Toe_jnt_061" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"Friction: {nm} нет"); continue; }
            foreach (var c in go.GetComponents<Collider>())
            {
                Debug.Log($"Friction: {nm} {c.GetType().Name} материал={(c.sharedMaterial != null ? c.sharedMaterial.name : "null")} "
                          + $"трение={(c.sharedMaterial != null ? c.sharedMaterial.staticFriction : -1)} "
                          + $"layer={go.layer}");
            }
        }
        EditorApplication.Exit(0);
    }
}