using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// КЛОН: ОДИН IDLE-КЛИП НА ЕЁ ЖЕ СКЕЛЕТЕ (Задание 2).
/// Клип R_Dwarf_Idle уже запечён на костях Roxy (пути Armature/Hips/...),
/// поэтому сэмплируем его напрямую через AnimationClip.SampleAnimation —
/// как ClipSampler. Animator/avatar не нужны, привязка по путям костей.
/// В углу экрана — счётчик угла бедра (доказательство, что клон ДВИГАЕТСЯ),
/// те же значения пишутся в Docs/clone_hip.txt.
/// </summary>
public class RoxyIdleClonePlayer : MonoBehaviour
{
    public Transform rigRoot;
    public AnimationClip idleClip;
    public float speed = 1f;
    public string dumpPath = @"C:\SAIRON\RoxyBase\Docs\clone_hip.txt";

    Transform _hips;
    float _t;
    int _tick;
    readonly StringBuilder _sb = new StringBuilder();
    float _lastDeg = -9999f;

    void Start()
    {
        if (rigRoot == null) rigRoot = transform;
        _hips = Find(rigRoot, "Hips");
        if (idleClip != null)
        {
            idleClip.wrapMode = WrapMode.Loop;
            _sb.AppendLine("# t(s) hips.localEulerX(deg) hips.localEulerY(deg) leftLegX(deg)");
        }
        Debug.Log($"[IDLECLONE] клип={(idleClip != null ? idleClip.name : "НЕТ")} " +
                  $"len={(idleClip != null ? idleClip.length : 0f):F2} с, Hips={(_hips != null)}");
    }

    void Update()
    {
        if (idleClip == null) return;
        float len = Mathf.Max(0.01f, idleClip.length);
        _t = Mathf.Repeat(_t + Time.deltaTime * speed, len);
        idleClip.SampleAnimation(rigRoot.gameObject, _t);

        if (++_tick % 6 == 0 && _hips != null)
        {
            float x = _hips.localRotation.eulerAngles.x;
            if (x > 180f) x -= 360f;
            float y = _hips.localRotation.eulerAngles.y;
            if (y > 180f) y -= 360f;
            var leg = Find(rigRoot, "Left leg");
            float lx = 0f;
            if (leg != null) { lx = leg.localRotation.eulerAngles.x; if (lx > 180f) lx -= 360f; }
            _sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F2} {1:F2} {2:F2} {3:F2}", _t, x, y, lx));
            _lastDeg = x;
            try { File.WriteAllText(dumpPath, _sb.ToString()); } catch { }
        }
    }

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(12, 12, 520, 90),
            $"IDLE clone: t={_t:F2}/{idleClip?.length ?? 0f:F2} s\n" +
            $"hips.localEulerX = {_lastDeg:F1} deg\n" +
            $"клип: {(idleClip != null ? idleClip.name : "НЕТ")}");
    }

    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
