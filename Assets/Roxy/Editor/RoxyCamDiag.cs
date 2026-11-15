// RoxyCamDiag.cs (Editor) — где камера и где тело в сохранённой сцене.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyCamDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);

        var cam = Camera.main;
        var root = GameObject.Find("Root_jnt_02");

        Debug.Log($"Cam: Camera.main={(cam != null)}");
        if (cam != null)
        {
            Debug.Log($"Cam: позиция={cam.transform.position} поворот={cam.transform.rotation.eulerAngles} " +
                      $"fov={cam.fieldOfView} near={cam.nearClipPlane} far={cam.farClipPlane} " +
                      $"cullingMask={cam.cullingMask} enabled={cam.enabled}");
            Debug.Log($"Cam: background={cam.backgroundColor} clearFlags={cam.clearFlags}");
        }

        if (root == null) { Debug.Log("Cam: НЕТ Root_jnt_02"); EditorApplication.Exit(1); return; }
        Debug.Log($"Cam: корень={root.transform.position} layer={root.layer}");

        // габарит тела по коллайдерам и мешам
        var cols = root.GetComponentsInChildren<Collider>();
        float minY = float.MaxValue, maxY = float.MinValue;
        Bounds all = new Bounds(root.transform.position, Vector3.zero);
        bool first = true;
        foreach (var c in cols)
        {
            if (c == null) continue;
            minY = Mathf.Min(minY, c.bounds.min.y);
            maxY = Mathf.Max(maxY, c.bounds.max.y);
            if (first) { all = c.bounds; first = false; } else all.Encapsulate(c.bounds);
        }
        Debug.Log($"Cam: коллайдеров={cols.Length} габарит центра={all.center} размер={all.size} " +
                  $"Y от {minY:F2} до {maxY:F2}");

        // есть ли скины и в каких слоях
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            Debug.Log($"Cam: скин [{smr.gameObject.name}] layer={smr.gameObject.layer} " +
                      $"enabled={smr.enabled} bounds={smr.bounds.center}/{smr.bounds.size} " +
                      $"rootBone={(smr.rootBone != null ? smr.rootBone.name : "null")}");

        // расстояние камеры до тела
        if (cam != null)
        {
            float d = Vector3.Distance(cam.transform.position, all.center);
            Debug.Log($"Cam: расстояние камера→тело={d:F2} м");
            Vector3 vp = cam.WorldToViewportPoint(all.center);
            Debug.Log($"Cam: тело в viewport={vp} (0..1 = в кадре, z>0 = перед камерой)");
        }

        EditorApplication.Exit(0);
    }
}