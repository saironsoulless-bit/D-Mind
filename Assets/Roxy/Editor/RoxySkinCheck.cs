// RoxySkinCheck.cs (Editor) — деформируется ли МЕШ, т.е. скин привязан к тем же костям?
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxySkinCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);

        foreach (var smr in GameObject.FindObjectsOfType<SkinnedMeshRenderer>())
        {
            var bones = smr.bones;
            int withAB = 0, withRB = 0, plain = 0;
            foreach (var b in bones)
            {
                if (b == null) continue;
                if (b.GetComponent<ArticulationBody>() != null) withAB++;
                else if (b.GetComponent<Rigidbody>() != null) withRB++;
                else plain++;
            }
            Debug.Log($"SK: скин [{smr.gameObject.name}] mesh={(smr.sharedMesh != null ? smr.sharedMesh.name : "-")} " +
                      $"костей={bones.Length} с ArticulationBody={withAB} Rigidbody={withRB} обычных={plain}");
            Debug.Log($"SK:   updateWhenOffscreen={smr.updateWhenOffscreen} " +
                      $"rootBone={(smr.rootBone != null ? smr.rootBone.name : "null")} " +
                      $"bounds={smr.bounds.size}");

            // первые 5 костей с их телом
            int n = 0;
            foreach (var b in bones)
            {
                if (b == null || n >= 5) break;
                Debug.Log($"SK:     кость[{n}] {b.name} AB={b.GetComponent<ArticulationBody>() != null}");
                n++;
            }
        }

        // а есть ли вообще SkinnedMeshRenderer и где рендерится
        var root = GameObject.Find("Root_jnt_02");
        Debug.Log($"SK: SkinnedMeshRenderer в теле={root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length}");
        Debug.Log($"SK: MeshRenderer в теле={root.GetComponentsInChildren<MeshRenderer>(true).Length}");

        EditorApplication.Exit(0);
    }
}