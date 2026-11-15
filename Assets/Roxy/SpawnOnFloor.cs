// SpawnOnFloor.cs — сажает тело на пол при старте.
// Причина бага: после импорта .glb корень оказался на ~13 м, тело падало с высоты.
using UnityEngine;

public class SpawnOnFloor : MonoBehaviour
{
    public Transform root;          // Root_jnt_02
    public float targetLowestY = 0.02f;

    void Start()
    {
        if (root == null)
        {
            var t = transform.Find("Root_jnt_02");
            if (t != null) root = t;
            else
            {
                foreach (var tr in GetComponentsInChildren<Transform>(true))
                    if (tr.name == "Root_jnt_02") { root = tr; break; }
            }
        }
        if (root == null) { Debug.LogError("Spawn: не найден Root_jnt_02"); return; }

        var rootAB = root.GetComponent<ArticulationBody>();
        if (rootAB == null) { Debug.LogError("Spawn: у корня нет ArticulationBody"); return; }

        Debug.Log($"Spawn: стартовая позиция корня = {root.position}");

        // найти самый низкий коллайдер и опустить корень так, чтобы он лёг на пол
        for (int iter = 0; iter < 8; iter++)
        {
            float lowest = float.MaxValue;
            foreach (var c in root.GetComponentsInChildren<Collider>())
                if (c != null && c.bounds.min.y < lowest) lowest = c.bounds.min.y;

            if (lowest == float.MaxValue) break;

            float delta = lowest - targetLowestY;
            if (Mathf.Abs(delta) < 0.005f) break;

            Vector3 p = root.position - new Vector3(0f, delta, 0f);
            rootAB.TeleportRoot(p, root.rotation);
            Physics.SyncTransforms();
        }

        // остаточные скорости в ноль
        foreach (var b in root.GetComponentsInChildren<ArticulationBody>())
        {
            b.linearVelocity = Vector3.zero;
            b.angularVelocity = Vector3.zero;
        }

        Debug.Log($"Spawn: посажено, корень = {root.position}");
    }
}