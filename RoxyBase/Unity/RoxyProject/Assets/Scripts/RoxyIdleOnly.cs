using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// КЛОН: ТОЛЬКО IDLE. Оставляет рабочий ретаргет RoxyAnimPlayer (Human -> мастер),
/// но жёстко фиксирует ОДИН Human-клип IDLE и блокирует любые переключения.
/// </summary>
public class RoxyIdleOnly : MonoBehaviour
{
    public RoxyAnimPlayer player;
    public AnimationClip idleClip;
    public string idleNameHint = "idle";

    void Start()
    {
        if (player == null) player = FindObjectOfType<RoxyAnimPlayer>();
        if (player == null) { Debug.LogError("[IDLE] нет RoxyAnimPlayer"); return; }

        // оставляем РОВНО один клип-клон: Human IDLE
        player.humanClips.Clear();
        if (idleClip != null) player.humanClips.Add(idleClip);
        player.gameClips.Clear();
        player.source = RoxyAnimPlayer.AnimSource.Human;
        player.humanIndex = 0;
        player.paused = false;
        player.PlayCurrent();
        Debug.Log($"[IDLE] только IDLE: {(idleClip != null ? idleClip.name : "null")}, клипов {player.humanClips.Count}");
    }

    void Update()
    {
        if (player == null) return;
        // блокируем любые переключения источника/клипа
        if (player.source != RoxyAnimPlayer.AnimSource.Human) player.source = RoxyAnimPlayer.AnimSource.Human;
        if (player.humanIndex != 0) { player.humanIndex = 0; player.PlayCurrent(); }
    }
}

/// <summary>Выключает обработку клавиш в RoxyAnimPlayer (клоны не должны переключать).</summary>
public class RoxyIdleLock : MonoBehaviour { }
