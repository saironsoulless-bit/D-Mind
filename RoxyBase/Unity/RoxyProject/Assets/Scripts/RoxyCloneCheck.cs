using System.IO;
using UnityEngine;

/// <summary>Проверка: клон реально проигрывает IDLE (пишет файл каждые 0.25 с).</summary>
public class RoxyCloneIdleCheck : MonoBehaviour
{
    public Transform hips;
    public Transform hand;
    float _t; int _n;
    readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder();
    void Update()
    {
        _t += Time.deltaTime;
        if (_t < 0.25f) return;
        _t = 0f; _n++;
        float hx = hips != null ? hips.localRotation.eulerAngles.x : 0f;
        float hy = hips != null ? hips.localRotation.eulerAngles.y : 0f;
        float wx = hand != null ? hand.localRotation.eulerAngles.x : 0f;
        _sb.AppendLine($"{_n} {Time.time:F2} hipsX={hx:F1} hipsY={hy:F1} handX={wx:F1}");
        if (_n % 4 == 0)
        {
            try { File.WriteAllText(@"C:\SAIRON\RoxyBase\Docs\clone_anim.txt", _sb.ToString()); } catch { }
        }
    }
}
