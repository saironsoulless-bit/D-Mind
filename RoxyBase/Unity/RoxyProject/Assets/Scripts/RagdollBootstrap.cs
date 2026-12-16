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
        // НЕ ПЕРЕБИВАТЬ РЕЖИМ, ЕСЛИ ЕСТЬ ДРАЙВЕР.
        //
        // ЗАМЕР (плеер Stage 16): кукла падала в рэгдолл, хотя мозг был
        // загружен и сеть включена. Причина — здесь ставился FixedUpdate,
        // а RoxyDriver.Awake() ставит Script. Порядок Awake не определён:
        // если Bootstrap срабатывал ПОСЛЕ драйвера, режим откатывался в
        // FixedUpdate, и драйвер в Update упирался в
        //     if (Physics.simulationMode != SimulationMode.Script) return;
        // то есть вообще не шагал физику и НЕ ВЫЗЫВАЛ cord.Think().
        // Сеть не работала, кукла падала (высота 22% вместо 99%).
        //
        // Теперь: если на сцене есть RoxyDriver, режимом управляет он.
        bool hasDriver = FindFirstObjectByType<RoxyDriver>() != null;
        if (!Application.isBatchMode && !hasDriver)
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
