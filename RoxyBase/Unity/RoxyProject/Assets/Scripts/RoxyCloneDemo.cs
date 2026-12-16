using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// ДЕМО КЛОНА — переход, движение вперёд, съёмка кадров.
///
/// Задачи:
///   1. показать переход стойка -> ходьба (0.5-1.0 с по ТЗ);
///   2. показать, что Клон ЕДЕТ ВПЕРЁД, а не шагает на месте;
///   3. доказать замерами, что скелет цел (габарит меша, анатомия костей);
///   4. сохранить PNG-серию — внешний захват окна здесь не работает.
///
/// Ключи:
///   -clonecapture [dir]  — снять серию и выйти
/// </summary>
public class RoxyCloneDemo : MonoBehaviour
{
    public RoxyClone clone;
    public Camera cam;
    public Transform cameraTarget;
    public KinematicRootMotion rootMotion;
    public Transform liveRoxy;

    [Header("Съёмка")]
    public string shotDir;
    public int framesToCapture = 30;
    public float captureInterval = 0.07f;

    bool _capturing;
    float _capT;
    int _capIndex;
    readonly StringBuilder _log = new StringBuilder();
    readonly List<string> _shots = new List<string>();
    Vector3 _startPos;
    float _firstTravelT;

    void Start()
    {
        ParseArgs();
        if (clone != null) clone.Build();
        if (cameraTarget != null) _startPos = cameraTarget.position;

        _log.AppendLine("# ДЕМО КЛОНА — ПЕРЕХОД И ДВИЖЕНИЕ ВПЕРЁД");
        _log.AppendLine($"старт: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        if (clone != null)
        {
            _log.AppendLine($"клип: {clone.clipLength:F2} с");
            _log.AppendLine($"Animator: {(clone.animator != null ? clone.animator.name : "НЕТ")}");
            _log.AppendLine($"задержка стойки: {clone.startDelay:F2} с");
            _log.AppendLine($"смешивание: {clone.blendTime:F2} с");
        }
        if (rootMotion != null)
            _log.AppendLine($"скорость: {rootMotion.speed:F2} м/с, возврат через {rootMotion.loopDistance:F0} м");
        _log.AppendLine($"живая Roxy: {(liveRoxy != null ? liveRoxy.name : "нет")}");
        _log.AppendLine();
    }

    void ParseArgs()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] != "-clonecapture") continue;
            string dir = "C:/SAIRON/Roxy/Stage17_Motion/shots";
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) dir = args[i + 1];
            shotDir = dir;
            _capturing = true;
            Directory.CreateDirectory(shotDir);
            Debug.Log($"[CLONE] захват кадров -> {shotDir}");
            return;
        }
    }

    void LateUpdate()
    {
        if (!_capturing || clone == null) return;

        float startAt = Mathf.Max(0f, clone.startDelay - 0.4f);
        if (Time.timeSinceLevelLoad < startAt) return;

        _capT += Time.deltaTime;
        if (_capT < captureInterval) return;
        _capT = 0f;

        if (_capIndex >= framesToCapture) { Finish(); return; }

        string p = Path.Combine(shotDir, $"clone_t{_capIndex:D3}.png");
        ScreenCapture.CaptureScreenshot(p);
        _shots.Add(p);

        float travel = cameraTarget != null ? Vector3.Distance(_startPos, cameraTarget.position) : 0f;
        float odometer = rootMotion != null ? rootMotion.travelled : 0f;
        if (_firstTravelT <= 0f && odometer > 0.05f) _firstTravelT = Time.timeSinceLevelLoad;

        _log.AppendLine(
            $"кадр {_capIndex:D3}  t={Time.timeSinceLevelLoad:F3}с  " +
            $"фаза={clone.phase:F3}  вес={clone.blendWeight:F3}  " +
            $"мотор={clone.lastMotorStepDeg:F2}°  " +
            $"одометр={odometer:F2}м  скорость={(rootMotion != null ? rootMotion.CurrentSpeed : 0f):F2}м/с");

        LogWorldCoords(_capIndex, travel);
        _capIndex++;
        _maxOdometer = Mathf.Max(_maxOdometer, odometer);
        _maxNetTravel = Mathf.Max(_maxNetTravel, travel);
    }

    float _maxOdometer;
    float _maxNetTravel;

    void LogWorldCoords(int idx, float travel)
    {
        var r = clone.animator != null ? clone.animator.transform : clone.transform;

        var hips = FindT(r, "Hips");
        var head = FindT(r, "Head");
        var lf = FindT(r, "Left Foot");
        var rf = FindT(r, "Right Foot");
        var le = FindT(r, "Left EyeBall");
        var lk = FindT(r, "Left Knee");
        if (hips == null) return;

        string S(Transform t) => t != null ? $"({t.position.x:F2},{t.position.y:F2},{t.position.z:F2})" : "?";

        bool feetOk = lf != null && rf != null
                      && lf.position.y < hips.position.y && rf.position.y < hips.position.y;
        bool headOk = head != null && head.position.y > hips.position.y;
        bool eyeOk = head != null && le != null && Vector3.Distance(le.position, head.position) < 0.35f;

        _log.AppendLine($"      МИР: таз={S(hips)} голова={S(head)} коленоЛ={S(lk)} " +
                        $"стопаЛ={S(lf)} глаз={S(le)}");
        _log.AppendLine($"      АНАТОМИЯ: стопы_ниже_таза={(feetOk ? "ДА" : "НЕТ!!")} " +
                        $"голова_выше={(headOk ? "ДА" : "НЕТ!!")} глаз_у_головы={(eyeOk ? "ДА" : "НЕТ!!")}");

        var smr = r.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null)
        {
            var b = smr.bounds;
            _log.AppendLine($"      МЕШ: центр={b.center.ToString("F2")} размер={b.size.ToString("F2")}");
        }
    }

    void Finish()
    {
        _capturing = false;

        float travel = cameraTarget != null ? Vector3.Distance(_startPos, cameraTarget.position) : 0f;

        _log.AppendLine();
        _log.AppendLine("# ИТОГ");
        _log.AppendLine($"кадров снято: {_shots.Count}");
        _log.AppendLine($"одометр (всего пройдено): {_maxOdometer:F2} м");
        _log.AppendLine($"чистое смещение от старта: {_maxNetTravel:F2} м " +
                        $"(цикл возвращает в начало при {rootMotion?.loopDistance:F1} м)");
        _log.AppendLine($"движение началось на t={_firstTravelT:F2} с (старт ходьбы: {clone.startDelay:F2} с)");
        _log.AppendLine($"скачок при старте перехода: {clone.motorStepAtBlendStartDeg:F2}°");
        _log.AppendLine($"макс. скачок за переход: {clone.maxMotorStepDuringBlendDeg:F2}°");

        Directory.CreateDirectory("C:/SAIRON/Roxy/Docs");
        File.WriteAllText(@"C:\SAIRON\Roxy\Docs\clone_transition.log", _log.ToString());
        Debug.Log("[CLONE] отчёт записан");
        Application.Quit(0);
    }

    static Transform FindT(Transform root, string n)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}
