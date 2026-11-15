// AttachRoxyAgent.cs (Editor) — вешает RoxyAgent на сцену и связывает тела.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Actuators;

public class AttachRoxyAgent
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);

        var rootGo = GameObject.Find("Root_jnt_02");
        if (rootGo == null) { Debug.LogError("Attach: нет Root_jnt_02"); EditorApplication.Exit(1); return; }

        // убрать старый контроллер/агент, чтобы не дублировать
        var old = rootGo.GetComponent<RoxyStandingController>();
        if (old != null) Object.DestroyImmediate(old);
        var oldAgent = rootGo.GetComponent<RoxyAgent>();
        if (oldAgent != null) Object.DestroyImmediate(oldAgent);
        var oldBp = rootGo.GetComponent<BehaviorParameters>();
        if (oldBp != null) Object.DestroyImmediate(oldBp);
        var oldDr = rootGo.GetComponent<DecisionRequester>();
        if (oldDr != null) Object.DestroyImmediate(oldDr);

        // агент
        var agent = rootGo.AddComponent<RoxyAgent>();
        agent.root = rootGo.transform;
        var gl = GameObject.Find("L_UpperLeg_jnt_054");
        var gr = GameObject.Find("R_UpperLeg_jnt_058");
        var kl = GameObject.Find("L_Knee_jnt_055");
        var kr = GameObject.Find("R_Knee_jnt_059");
        agent.hipL = gl != null ? gl.GetComponent<ArticulationBody>() : null;
        agent.hipR = gr != null ? gr.GetComponent<ArticulationBody>() : null;
        agent.kneeL = kl != null ? kl.GetComponent<ArticulationBody>() : null;
        agent.kneeR = kr != null ? kr.GetComponent<ArticulationBody>() : null;

        // спина, плечи, шея — противовес при толчках
        var sp = GameObject.Find("Spine_jnt_03");
        var sp1 = GameObject.Find("Spine1_jnt_04");
        var shL = GameObject.Find("L_Shoulder_jnt_028");
        var shR = GameObject.Find("R_Shoulder_jnt_042");
        var nk = GameObject.Find("Neck_jnt_05");
        agent.spine = sp != null ? sp.GetComponent<ArticulationBody>() : null;
        agent.spine1 = sp1 != null ? sp1.GetComponent<ArticulationBody>() : null;
        agent.shoulderL = shL != null ? shL.GetComponent<ArticulationBody>() : null;
        agent.shoulderR = shR != null ? shR.GetComponent<ArticulationBody>() : null;
        agent.neck = nk != null ? nk.GetComponent<ArticulationBody>() : null;

        // параметры поведения: 20 наблюдений, 10 непрерывных действий
        var bp = rootGo.AddComponent<BehaviorParameters>();
        bp.BehaviorName = "RoxyStand";
        bp.BrainParameters.VectorObservationSize = 20;
        bp.BrainParameters.NumStackedVectorObservations = 1;
        bp.BrainParameters.ActionSpec = ActionSpec.MakeContinuous(10);
        bp.BehaviorType = BehaviorType.Default;

        var dr = rootGo.AddComponent<DecisionRequester>();
        dr.DecisionPeriod = 5;
        dr.TakeActionsBetweenDecisions = true;

        Debug.Log($"Attach: агент добавлен. hipL={(agent.hipL != null)} hipR={(agent.hipR != null)} "
                  + $"kneeL={(agent.kneeL != null)} kneeR={(agent.kneeR != null)} "
                  + $"spine={(agent.spine != null)} spine1={(agent.spine1 != null)} "
                  + $"shoulderL={(agent.shoulderL != null)} shoulderR={(agent.shoulderR != null)} "
                  + $"obs={bp.BrainParameters.VectorObservationSize} "
                  + $"actions={bp.BrainParameters.ActionSpec.NumContinuousActions}");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Roxy/RoxyScene.unity");
        Debug.Log("Attach: сцена сохранена");
        EditorApplication.Exit(0);
    }
}