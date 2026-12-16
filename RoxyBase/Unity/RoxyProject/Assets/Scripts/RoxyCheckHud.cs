using System.Text;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИЧЕСКИЙ HUD ДЛЯ ЧЕК-ПЛЕЕРА.
///
/// Показывает в реальном времени:
///   • состояние мышц (сила каждого привода)
///   • сенсоры сети (входы)
///   • выходы сети (углы и силы)
///   • осязание (давление на зоны стоп)
///   • замер высоты/ЦМ/наклона
///
/// Управление:
///   Space — снять/поставить фиксатор
///   M     — включить/выключить нейросеть
///   B     — перезагрузить мозг с диска
///   R     — сброс позы
/// </summary>
public class RoxyCheckHud : MonoBehaviour
{
    public RoxySpinalCord cord;
    public RoxySkin skin;
    public RagdollRig rig;
    public RoxyBalance body;
    public RoxyMuscles muscles;

    [Header("Замер")]
    public float startHeight;
    public float minHeight;
    public float maxComError;
    public float maxFootLift;
    public float elapsed;
    public bool measuring;

    GUIStyle _s, _bold;
    StringBuilder _sb = new StringBuilder(4096);

    void Start()
    {
        if (cord == null) cord = GetComponent<RoxySpinalCord>();
        if (skin == null) skin = GetComponent<RoxySkin>();
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (body == null) body = GetComponent<RoxyBalance>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();

        if (rig != null) rig.EnsureInit();
        if (muscles != null) muscles.EnsureInit();
        if (body != null) body.EnsureInit();
        if (skin != null) { skin.rig = rig; skin.EnsureInit(); }

        if (cord != null)
        {
            cord.rig = rig; cord.muscles = muscles; cord.body = body; cord.skin = skin;
            cord.EnsureInit();
        }

        Debug.Log($"[CHECK] готов: cord={cord != null} skin={skin != null} " +
                  $"bodies={(rig != null ? rig.bodies.Length : 0)} " +
                  $"muscles={(muscles != null ? muscles.Count : 0)}");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && rig != null)
        {
            bool f = !rig.frozen;
            rig.SetFrozen(f);
            if (!f)
            {
                // начать замер
                measuring = true;
                elapsed = 0f;
                startHeight = rig.pelvis != null ? rig.pelvis.position.y : 0f;
                minHeight = startHeight;
                maxComError = 0f;
                maxFootLift = 0f;
            }
            Debug.Log($"[CHECK] фиксатор={(f ? "ВКЛ" : "ВЫКЛ")}");
        }

        if (Input.GetKeyDown(KeyCode.M) && cord != null)
        {
            cord.active = !cord.active;
            Debug.Log($"[CHECK] нейросеть={(cord.active ? "ВКЛ" : "ВЫКЛ")}");
        }

        if (Input.GetKeyDown(KeyCode.B) && cord != null)
        {
            cord.LoadBrain();
        }

        if (Input.GetKeyDown(KeyCode.R) && rig != null)
        {
            rig.ResetPose();
            measuring = false;
        }

        // накопление замера
        if (measuring && rig != null && rig.pelvis != null)
        {
            elapsed += Time.deltaTime;
            float h = rig.pelvis.position.y;
            minHeight = Mathf.Min(minHeight, h);
            if (body != null) maxComError = Mathf.Max(maxComError, body.comError);

            var lf = FindBone("Left Foot");
            var rf = FindBone("Right Foot");
            if (lf != null) maxFootLift = Mathf.Max(maxFootLift, Mathf.Abs(lf.position.y - 0.09f));
            if (rf != null) maxFootLift = Mathf.Max(maxFootLift, Mathf.Abs(rf.position.y - 0.09f));
        }
    }

    Transform FindBone(string n)
    {
        if (rig == null || rig.bodies == null) return null;
        foreach (var rb in rig.bodies)
            if (rb != null && rb.name == n) return rb.transform;
        return null;
    }

    void EnsureStyles()
    {
        if (_s != null) return;
        _s = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
        _s.normal.textColor = Color.white;
        _bold = new GUIStyle(_s) { fontStyle = FontStyle.Bold };
        _bold.normal.textColor = Color.cyan;
    }

    void OnGUI()
    {
        EnsureStyles();
        _sb.Clear();

        // ---- заголовок ----
        _sb.AppendLine("<b>ROXY — ЧЕК ФИЗИКИ И НЕЙРОСЕТИ</b>");
        _sb.AppendLine($"тел: {(rig != null ? rig.bodies.Length : 0)}  " +
                       $"мышц: {(muscles != null ? muscles.Count : 0)}  " +
                       $"FPS: {(int)(1f / Mathf.Max(1e-4f, Time.smoothDeltaTime))}");
        _sb.AppendLine($"фиксатор: {(rig != null && rig.frozen ? "<color=yellow>ВКЛ</color>" : "выкл")}   " +
                       $"сеть: {(cord != null && cord.active ? "<color=lime>ВКЛ</color>" : "<color=red>ВЫКЛ</color>")}");
        _sb.AppendLine("");

        // ---- замер ----
        if (measuring && startHeight > 0.01f)
        {
            float pct = 100f * minHeight / startHeight;
            string color = pct > 85f ? "lime" : (pct > 50f ? "yellow" : "red");
            _sb.AppendLine("<b>ЗАМЕР СТОЙКИ</b>");
            _sb.AppendLine($"  время:     {elapsed:F1} с");
            _sb.AppendLine($"  высота:    <color={color}>{pct:F0}%</color> (мин {minHeight:F3} из {startHeight:F3})");
            _sb.AppendLine($"  ЦМ ошибка: {maxComError * 100:F1} см");
            _sb.AppendLine($"  подъём стоп: {maxFootLift * 100:F1} см");
            _sb.AppendLine("");
        }

        // ---- состояние тела ----
        if (rig != null && rig.pelvis != null)
        {
            _sb.AppendLine("<b>ТЕЛО</b>");
            _sb.AppendLine($"  таз Y: {rig.pelvis.position.y:F3}  X: {rig.pelvis.position.x:F3}");
            if (body != null)
                _sb.AppendLine($"  ЦМ: ({body.com.x:F2},{body.com.z:F2})  ошибка: {body.comError * 100:F1} см");
            _sb.AppendLine($"  наклон: вперёд {body?.tiltFwdDeg ?? 0:F1}°  вбок {body?.tiltSideDeg ?? 0:F1}°");
            _sb.AppendLine("");
        }

        // ---- мышцы ----
        if (muscles != null)
        {
            _sb.AppendLine("<b>МЫШЦЫ (сила привода)</b>");
            int shown = 0;
            foreach (var m in muscles.All)
            {
                var d = m.joint.slerpDrive;
                float pct = d.maximumForce / Mathf.Max(1f, RoxyMuscles.ForceFor(m.group)) * 100f;
                string c = pct > 60f ? "lime" : (pct > 20f ? "yellow" : "gray");
                _sb.AppendLine($"  {m.bone,-12} <color={c}>{pct,5:F0}%</color>  " +
                               $"spring={d.positionSpring,6:F0}  цель={m.joint.targetRotation.eulerAngles.y,6:F1}");
                if (++shown >= 10) break;
            }
            _sb.AppendLine("");
        }

        // ---- осязание ----
        if (skin != null)
        {
            _sb.AppendLine("<b>ОСЯЗАНИЕ (давление, Н)</b>");
            _sb.AppendLine($"  стопа L: пятка {skin.footPressureL[0],5:F0}  носок {skin.footPressureL[1],5:F0}  " +
                           $"внутр {skin.footPressureL[2],5:F0}  наружн {skin.footPressureL[3],5:F0}");
            _sb.AppendLine($"  стопа R: пятка {skin.footPressureR[0],5:F0}  носок {skin.footPressureR[1],5:F0}  " +
                           $"внутр {skin.footPressureR[2],5:F0}  наружн {skin.footPressureR[3],5:F0}");
            _sb.AppendLine($"  вес: L {skin.weightLeft,6:F0}  R {skin.weightRight,6:F0}");
            _sb.AppendLine($"  касания: торс {skin.torsoPressure,5:F0}  голова {skin.headPressure,5:F0}  " +
                           $"руки {skin.armPressure,5:F0}");
            _sb.AppendLine("");
        }

        // ---- выходы сети ----
        if (cord != null && cord.lastMotor != null)
        {
            _sb.AppendLine("<b>ВЫХОДЫ СЕТИ</b>");
            int n = Mathf.Min(cord.lastMotor.Length, 16);
            for (int i = 0; i < n; i++)
            {
                string c = cord.lastMotor[i] >= 0 ? "lime" : "orange";
                _sb.Append($"{cord.lastMotor[i],6:F2} ");
                if ((i + 1) % 8 == 0) _sb.AppendLine();
            }
            _sb.AppendLine("");
        }

        _sb.AppendLine("<color=gray>Space фиксатор | M сеть | B мозг | R сброс</color>");

        var rect = new Rect(10, 10, 560, 900);
        GUI.Box(new Rect(rect.x - 4, rect.y - 4, rect.width + 8, rect.height + 8), "");
        GUI.Label(rect, _sb.ToString(), _s);
    }
}