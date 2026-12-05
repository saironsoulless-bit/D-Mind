using UnityEngine;

/// <summary>
/// Точка входа собранной игры.
/// Обычный запуск — интерактивная кукла (Space/T/M/B).
/// Ключи командной строки:
///   -autodemo [dir] — автоматический прогон со скриншотами и выходом
///   -floorprobe     — рантайм-замер проникновения под пол
/// </summary>
public class RagdollBootstrap : MonoBehaviour
{
    void Awake()
    {
        // В обычной игре физика должна идти сама. В batchmode редактора тесты
        // переключают режим на Script вручную, поэтому здесь выставляем
        // FixedUpdate ТОЛЬКО когда работаем не в batchmode.
        if (!Application.isBatchMode)
            Physics.simulationMode = SimulationMode.FixedUpdate;

        var rig = FindFirstObjectByType<RagdollRig>();
        if (rig == null) return;

        string[] args = System.Environment.GetCommandLineArgs();

        // рантайм-замер пола
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] != "-floorprobe") continue;
            if (rig.GetComponent<FloorProbe>() == null) rig.gameObject.AddComponent<FloorProbe>();
            Debug.Log("[BOOT] floorprobe enabled");
            break;
        }

        // авто-демо
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] != "-autodemo") continue;
            string dir = "C:/SAIRON/Roxy/Stage15_Ragdoll/shots";
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) dir = args[i + 1];
            rig.EnableAutoDemo(dir);
            Debug.Log($"[BOOT] autodemo -> {dir}");
            return;
        }
    }
}
