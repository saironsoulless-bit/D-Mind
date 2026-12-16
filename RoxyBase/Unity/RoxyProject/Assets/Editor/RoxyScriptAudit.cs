using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОТЧЁТ: что за скрипты висят на кукле и что из них активно.
/// Нужен, чтобы заказчик убедился: скриптового управления не осталось.
/// </summary>
public static class RoxyScriptAudit
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/script_audit.log";

    [MenuItem("Roxy/Аудит скриптов")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");

        Line($"# АУДИТ СКРИПТОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"ROXY_MASTER найден: {root != null}");
        if (root == null) { File.WriteAllText(OutLog, R.ToString()); EditorApplication.Exit(1); return; }

        Line("");
        Line("=== КОМПОНЕНТЫ НА ROXY_MASTER ===");
        foreach (var mb in root.GetComponents<MonoBehaviour>())
        {
            if (mb == null) { Line("  (пустой слот)"); continue; }
            string state = mb.enabled ? "ВКЛЮЧЁН" : "выключен";
            Line($"  {mb.GetType().Name,-22} : {state}");
        }

        Line("");
        Line("=== КОМПОНЕНТЫ В ДЕТЯХ ===");
        int others = 0;
        foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            if (mb.transform == root.transform) continue;
            string state = mb.enabled ? "ВКЛЮЧЁН" : "выключен";
            Line($"  {mb.GetType().Name,-22} на {mb.name} : {state}");
            others++;
        }
        if (others == 0) Line("  (нет)");

        Line("");
        Line("=== ЧТО МОЖЕТ УПРАВЛЯТЬ ===");
        var bal = root.GetComponent<RoxyBalance>();
        var drv = root.GetComponent<RoxyDriver>();
        var cord = root.GetComponent<RoxySpinalCord>();

        Line($"  RoxyBalance: {(bal == null ? "НЕТ" : (bal.enabled ? "ВКЛЮЧЁН" : "выключен"))}" +
             (bal != null && bal.enabled ? $"  enabledBalance={bal.enabledBalance}" : ""));
        Line($"  RoxyDriver:  {(drv == null ? "НЕТ" : (drv.enabled ? "ВКЛЮЧЁН" : "выключен"))}");
        Line($"  RoxySpinalCord: {(cord == null ? "НЕТ" : (cord.enabled ? "ВКЛЮЧЁН" : "выключен"))}" +
             (cord != null && cord.enabled ? $"  active={cord.active}" : ""));

        Line("");
        Line("=== МЫШЦЫ (приводы) ===");
        var mus = root.GetComponent<RoxyMuscles>();
        if (mus != null)
        {
            mus.EnsureInit();
            Line($"  RoxyMuscles: {(mus.enabled ? "ВКЛЮЧЁН" : "выключен")}, приводов {mus.Count}");
            int stiff = 0;
            foreach (var m in mus.All)
                if (m.joint.slerpDrive.positionSpring > 1f) stiff++;
            Line($"  приводов с пружиной > 0: {stiff}");
        }

        Line("");
        Line("=== ТЕЛА ===");
        var rig = root.GetComponent<RagdollRig>();
        if (rig != null)
        {
            rig.EnsureInit();
            int dyn = 0, kin = 0;
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                if (rb.isKinematic) kin++; else dyn++;
            }
            Line($"  тел: {rig.bodies.Length}, динамических {dyn}, kinematic {kin}");
            Line($"  frozen = {rig.frozen}");
        }

        Line("");
        Line("=== ВЕРДИКТ ===");
        bool anyControl = (bal != null && bal.enabled && bal.enabledBalance)
                       || (cord != null && cord.enabled && cord.active);
        Line(anyControl
            ? "  СКРИПТОВОЕ УПРАВЛЕНИЕ АКТИВНО"
            : "  чистый рэгдолл — управление не активно");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}