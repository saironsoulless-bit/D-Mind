using System.Text;
using UnityEngine;

/// <summary>
/// HUD ПЛЕЕРА ПРОСМОТРА.
///
/// Показывает то, что нельзя понять на глаз:
///   • НЕЙРО-ROXY: живая ли она (frozen, кинематические тела), высота таза,
///     ЦМ, наклон, включена ли сеть. Клавиша N выключает сеть — и видно,
///     что тело живое, а не замороженное.
///   • КЛОН: идёт по анимации, скорость из длины шага, фаза.
///
/// Tab — переключить камеру между нейро-Roxy и Клоном.
/// </summary>
public class RoxyViewHud : MonoBehaviour
{
    public RoxyClone clone;
    public KinematicRootMotion cloneMotion;
    public RoxyStanceView stance;
    public Transform followTarget;

    public RoxyViewCamera viewCam;
    public Transform neuralTarget;
    public Transform cloneTarget;

    public GUIStyle style;

    float _fpsT;
    int _fpsFrames;
    float _fps = 60f;
    readonly StringBuilder _sb = new StringBuilder(700);

    void Update()
    {
        _fpsT += Time.unscaledDeltaTime;
        _fpsFrames++;
        if (_fpsT >= 0.5f)
        {
            _fps = _fpsFrames / _fpsT;
            _fpsT = 0f;
            _fpsFrames = 0;
        }

        if (Input.GetKeyDown(KeyCode.Tab) && viewCam != null)
        {
            bool onClone = viewCam.target == cloneTarget;
            viewCam.target = onClone ? neuralTarget : cloneTarget;
            Debug.Log($"[VIEW] камера -> {(onClone ? "НЕЙРО-ROXY" : "КЛОН")}");
        }
    }

    void OnGUI()
    {
        if (style == null)
            style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                richText = true,
                alignment = TextAnchor.UpperLeft
            };

        _sb.Length = 0;
        _sb.AppendLine("<b>ROXY — ПРОСМОТР</b>");
        _sb.AppendLine($"fps {_fps:F0}    физика: {Physics.simulationMode}    " +
                       $"камера: {(viewCam != null && viewCam.target == cloneTarget ? "КЛОН" : "НЕЙРО-ROXY")}");

        if (stance != null)
        {
            var rig = stance.rig;
            int kin = 0, dyn = 0;
            if (rig != null && rig.bodies != null)
                foreach (var rb in rig.bodies)
                {
                    if (rb == null) continue;
                    if (rb.isKinematic) kin++; else dyn++;
                }

            bool alive = !rig || !rig.frozen;
            _sb.AppendLine();
            _sb.AppendLine("<b>НЕЙРО-ROXY — на обученном мозге</b>");
            _sb.AppendLine($"тело         {(alive ? "<color=#7fe07f>живое</color>" : "<color=#ff6666>ЗАМОРОЖЕНО</color>")}   " +
                           $"frozen={(rig != null ? rig.frozen.ToString() : "?")}   " +
                           $"кинематических {kin}, динамических {dyn}");
            _sb.AppendLine($"сеть         {(stance.brainOn ? "<color=#7fe07f>ВКЛ</color>" : "<color=#ff6666>ВЫКЛ</color>")}   (N — переключить)");
            _sb.AppendLine($"высота таза  {stance.HeightPercent:F0}%   ({stance.pelvisHeight:F3} м)");
            _sb.AppendLine($"ЦМ ошибка    {stance.comErrorCm:F1} см");
            _sb.AppendLine($"наклон       {stance.tiltDeg:F1}°");
        }

        if (clone != null)
        {
            _sb.AppendLine();
            _sb.AppendLine("<b>КЛОН — идёт по эталонной анимации</b>");
            _sb.AppendLine($"скорость     {(cloneMotion != null ? cloneMotion.CurrentSpeed : 0f):F2} м/с   " +
                           $"(шаг {clone.measuredStride:F2} м)");
            _sb.AppendLine($"фаза         {clone.phase:F2}   пройдено {(cloneMotion != null ? cloneMotion.travelled : 0f):F1} м");
        }

        _sb.AppendLine();
        _sb.AppendLine("<i>Tab — камера, ЛКМ — вращать, колесо — зум, 1-4 — ракурсы, N — сеть</i>");

        var r = new Rect(16f, 16f, 580f, 330f);
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(r.x + 12f, r.y + 10f, r.width - 24f, r.height - 20f), _sb.ToString(), style);
    }
}
