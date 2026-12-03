using UnityEngine;

/// <summary>
/// Проигрывает AnimationClip на скрытом риге-источнике.
/// Использует AnimationClip.SampleAnimation — не требует Animator,
/// поэтому работает с любым ригом, чьи пути совпадают с путями клипа.
/// </summary>
public class ClipSampler : MonoBehaviour
{
    public GameObject rig;
    public AnimationClip clip;
    public float speed = 1f;
    public bool playing = true;

    float time;

    public void SetClip(AnimationClip c)
    {
        clip = c;
        time = 0f;
        if (c != null && rig != null) c.SampleAnimation(rig, 0f);
    }

    public void SetSpeed(float s) => speed = s;

    void Update()
    {
        if (!playing || clip == null || rig == null) return;
        float len = clip.length;
        if (len <= 0.0001f) return;
        time += Time.deltaTime * speed;
        if (time > len) time %= len;
        clip.SampleAnimation(rig, time);
    }
}
