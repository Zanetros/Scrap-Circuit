using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    public static class PlayerTurnAnimGenerator
    {
        public const string IdleAnimPath = "Assets/_Project/Art/Animations/Player/Player_Idle.fbx";
        public const string ControllerPath = "Assets/_Project/Art/Animations/Player/AC_Player.controller";
        public const string TurnLeftClipPath = "Assets/_Project/Art/Animations/Player/Player_Turn_Left.anim";
        public const string TurnRightClipPath = "Assets/_Project/Art/Animations/Player/Player_Turn_Right.anim";

        private const string TurnStateName = "TurnInPlace";
        private const string LocomotionStateName = "Locomotion";
        private const float CycleDuration = 0.52f;
        private const float SampleRate = 30f;
        private const int SampleSteps = 24;

        public readonly struct TurnClips
        {
            public readonly AnimationClip Left;
            public readonly AnimationClip Right;

            public TurnClips(AnimationClip left, AnimationClip right)
            {
                Left = left;
                Right = right;
            }
        }

        [MenuItem("Tools/Scrap Circuit/Generate Turn-In-Place Animations")]
        public static void GenerateTurnAnimationsAndUpdateController()
        {
            AnimationClip idleClip = PlayerIdleAnimGenerator.LoadOrGenerateRoboticIdleClip()
                ?? LoadFirstAnimationClip(IdleAnimPath);
            if (idleClip == null)
            {
                Debug.LogError($"[PlayerTurnAnimGenerator] Could not load Idle clip from {IdleAnimPath}");
                return;
            }

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"[PlayerTurnAnimGenerator] AnimatorController not found at {ControllerPath}");
                return;
            }

            AttachTurnInPlaceToController(controller, idleClip);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PlayerTurnAnimGenerator] Generated {TurnLeftClipPath} & {TurnRightClipPath} and wired {TurnStateName} into {ControllerPath}.");
        }

        public static TurnClips GenerateTurnClips(AnimationClip idleClip)
        {
            if (idleClip == null)
            {
                throw new ArgumentNullException(nameof(idleClip));
            }

            AnimationClip turnLeft = BuildTurnClip(idleClip, -1f, "Player_Turn_Left");
            AnimationClip turnRight = BuildTurnClip(idleClip, 1f, "Player_Turn_Right");

            SaveOrReplaceClip(turnLeft, TurnLeftClipPath);
            SaveOrReplaceClip(turnRight, TurnRightClipPath);
            AssetDatabase.SaveAssets();

            return new TurnClips(
                AssetDatabase.LoadAssetAtPath<AnimationClip>(TurnLeftClipPath),
                AssetDatabase.LoadAssetAtPath<AnimationClip>(TurnRightClipPath));
        }

        public static void AttachTurnInPlaceToController(AnimatorController controller, AnimationClip idleClip)
        {
            if (controller == null || idleClip == null)
            {
                return;
            }

            TurnClips clips = GenerateTurnClips(idleClip);
            EnsureParameter(controller, "IsTurning", AnimatorControllerParameterType.Bool, 0f);
            EnsureParameter(controller, "TurnYaw", AnimatorControllerParameterType.Float, 0f);
            EnsureParameter(controller, "AnimSpeed", AnimatorControllerParameterType.Float, 1f);

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
            AnimatorState locomotionState = FindState(rootSm, LocomotionStateName);
            AnimatorState existingTurn = FindState(rootSm, TurnStateName);
            if (existingTurn != null)
            {
                rootSm.RemoveState(existingTurn);
            }

            AnimatorState turnState = controller.CreateBlendTreeInController(TurnStateName, out BlendTree turnTree, 0);
            turnState.iKOnFeet = false;
            turnState.speedParameterActive = true;
            turnState.speedParameter = "AnimSpeed";

            turnTree.name = "TurnInPlaceBlend";
            turnTree.blendType = BlendTreeType.Simple1D;
            turnTree.blendParameter = "TurnYaw";
            turnTree.useAutomaticThresholds = false;

            turnTree.AddChild(clips.Left, -1f);
            turnTree.AddChild(idleClip, 0f);
            turnTree.AddChild(clips.Right, 1f);

            if (locomotionState != null)
            {
                RemoveTransitionsTo(locomotionState, TurnStateName);

                AnimatorStateTransition toTurn = locomotionState.AddTransition(turnState);
                toTurn.hasExitTime = false;
                toTurn.duration = 0.14f;
                toTurn.AddCondition(AnimatorConditionMode.If, 0f, "IsTurning");
                toTurn.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

                AnimatorStateTransition backStopped = turnState.AddTransition(locomotionState);
                backStopped.hasExitTime = false;
                backStopped.duration = 0.14f;
                backStopped.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsTurning");

                AnimatorStateTransition backMoving = turnState.AddTransition(locomotionState);
                backMoving.hasExitTime = false;
                backMoving.duration = 0.08f;
                backMoving.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
            }

            EditorUtility.SetDirty(turnTree);
            EditorUtility.SetDirty(controller);
        }

        private static AnimationClip BuildTurnClip(AnimationClip idleSource, float turnSign, string clipName)
        {
            AnimationClip clip = new AnimationClip
            {
                name = clipName,
                frameRate = SampleRate
            };

            float baseSampleTime = Mathf.Min(0.1f, Mathf.Max(0f, idleSource.length * 0.25f));
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(idleSource);
            Dictionary<string, float> baseValues = new Dictionary<string, float>(bindings.Length);

            for (int i = 0; i < bindings.Length; i++)
            {
                EditorCurveBinding binding = bindings[i];
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(idleSource, binding);
                if (srcCurve == null)
                {
                    continue;
                }

                baseValues[binding.propertyName] = srcCurve.Evaluate(baseSampleTime);
            }

            float[] times = new float[SampleSteps + 1];
            for (int s = 0; s <= SampleSteps; s++)
            {
                times[s] = (s / (float)SampleSteps) * CycleDuration;
            }

            bool rightLeads = turnSign >= 0f;
            foreach (KeyValuePair<string, float> kvp in baseValues)
            {
                string prop = kvp.Key;
                float baseVal = kvp.Value;

                if (prop == "RootT.x" || prop == "RootT.z" || prop == "RootT.y")
                {
                    AnimationCurve rootCurve = BuildRootTranslationCurve(prop, baseVal, turnSign, times);
                    SetHumanoidCurve(clip, prop, rootCurve);
                    continue;
                }

                if (prop == "LeftFootT.y" || prop == "RightFootT.y")
                {
                    AnimationCurve footCurve = BuildFootLiftCurve(prop == "RightFootT.y", baseVal, rightLeads, times);
                    SetHumanoidCurve(clip, prop, footCurve);
                    continue;
                }

                if (IsAnimatedMuscle(prop))
                {
                    AnimationCurve muscleCurve = BuildSteppingMuscleCurve(prop, baseVal, turnSign, rightLeads, times);
                    SetHumanoidCurve(clip, prop, muscleCurve);
                }
                else
                {
                    AnimationCurve constant = AnimationCurve.Linear(0f, baseVal, CycleDuration, baseVal);
                    SetHumanoidCurve(clip, prop, constant);
                }
            }

            ApplyLoopingFootGroundedSettings(clip);
            return clip;
        }

        private static AnimationCurve BuildRootTranslationCurve(string prop, float baseVal, float turnSign, float[] times)
        {
            Keyframe[] keys = new Keyframe[times.Length];
            for (int i = 0; i < times.Length; i++)
            {
                float u = times[i] / CycleDuration;
                EvaluateStepBells(u, out float leadLift, out float trailLift);
                float val = baseVal;

                if (prop == "RootT.x")
                {
                    val = -turnSign * 0.018f * leadLift + turnSign * 0.018f * trailLift;
                }
                else if (prop == "RootT.z")
                {
                    val = 0f;
                }
                else if (prop == "RootT.y")
                {
                    val = baseVal;
                }

                keys[i] = new Keyframe(times[i], val);
            }

            return SmoothLoopCurve(keys);
        }

        private static AnimationCurve BuildFootLiftCurve(bool isRightFoot, float baseVal, bool rightLeads, float[] times)
        {
            Keyframe[] keys = new Keyframe[times.Length];
            for (int i = 0; i < times.Length; i++)
            {
                float u = times[i] / CycleDuration;
                EvaluateStepBells(u, out float leadLift, out float trailLift);
                float lift = isRightFoot ? (rightLeads ? leadLift : trailLift) : (rightLeads ? trailLift : leadLift);
                keys[i] = new Keyframe(times[i], baseVal + 0.07f * lift);
            }

            return SmoothLoopCurve(keys);
        }

        private static AnimationCurve BuildSteppingMuscleCurve(
            string prop,
            float baseVal,
            float turnSign,
            bool rightLeads,
            float[] times)
        {
            Keyframe[] keys = new Keyframe[times.Length];
            for (int i = 0; i < times.Length; i++)
            {
                float u = times[i] / CycleDuration;
                EvaluateStepBells(u, out float leadLift, out float trailLift);

                float rightLift = rightLeads ? leadLift : trailLift;
                float leftLift = rightLeads ? trailLift : leadLift;
                float stepDiff = leadLift - trailLift;
                float delta = 0f;

                switch (prop)
                {
                    case "Right Lower Leg Stretch": delta = -0.22f * rightLift; break;
                    case "Left Lower Leg Stretch": delta = -0.22f * leftLift; break;
                    case "Right Upper Leg Front-Back": delta = 0.14f * rightLift; break;
                    case "Left Upper Leg Front-Back": delta = 0.14f * leftLift; break;
                    case "Right Upper Leg In-Out": delta = (rightLeads ? 0.10f : -0.06f) * rightLift; break;
                    case "Left Upper Leg In-Out": delta = (!rightLeads ? 0.10f : -0.06f) * leftLift; break;
                    case "Right Upper Leg Twist In-Out": delta = (rightLeads ? 0.16f : -0.12f) * rightLift; break;
                    case "Left Upper Leg Twist In-Out": delta = (!rightLeads ? 0.16f : -0.12f) * leftLift; break;
                    case "Right Foot Up-Down": delta = -0.12f * rightLift; break;
                    case "Left Foot Up-Down": delta = -0.12f * leftLift; break;
                    case "Spine Twist Left-Right": delta = -turnSign * 0.08f * stepDiff; break;
                    case "Chest Twist Left-Right": delta = turnSign * 0.05f * stepDiff; break;
                    case "Spine Left-Right": delta = -turnSign * 0.04f * stepDiff; break;
                    case "Left Arm Front-Back": delta = turnSign * 0.06f * stepDiff; break;
                    case "Right Arm Front-Back": delta = -turnSign * 0.06f * stepDiff; break;
                }

                keys[i] = new Keyframe(times[i], Mathf.Clamp(baseVal + delta, -1f, 1f));
            }

            return SmoothLoopCurve(keys);
        }

        private static void EvaluateStepBells(float u, out float leadLift, out float trailLift)
        {
            float wrapped = Mathf.Repeat(u, 1f);
            leadLift = wrapped < 0.5f ? Mathf.Sin(wrapped * 2f * Mathf.PI) : 0f;
            trailLift = wrapped >= 0.5f ? Mathf.Sin((wrapped - 0.5f) * 2f * Mathf.PI) : 0f;
        }

        private static bool IsAnimatedMuscle(string prop)
        {
            return prop == "Right Lower Leg Stretch"
                || prop == "Left Lower Leg Stretch"
                || prop == "Right Upper Leg Front-Back"
                || prop == "Left Upper Leg Front-Back"
                || prop == "Right Upper Leg In-Out"
                || prop == "Left Upper Leg In-Out"
                || prop == "Right Upper Leg Twist In-Out"
                || prop == "Left Upper Leg Twist In-Out"
                || prop == "Right Foot Up-Down"
                || prop == "Left Foot Up-Down"
                || prop == "Spine Twist Left-Right"
                || prop == "Chest Twist Left-Right"
                || prop == "Spine Left-Right"
                || prop == "Left Arm Front-Back"
                || prop == "Right Arm Front-Back";
        }

        private static void SetHumanoidCurve(AnimationClip clip, string propName, AnimationCurve curve)
        {
            EditorCurveBinding binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), propName);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static AnimationCurve SmoothLoopCurve(Keyframe[] keys)
        {
            if (keys.Length >= 2)
            {
                keys[keys.Length - 1].value = keys[0].value;
            }

            AnimationCurve curve = new AnimationCurve(keys);
            for (int i = 0; i < curve.length; i++)
            {
                curve.SmoothTangents(i, 0f);
            }

            return curve;
        }

        private static void ApplyLoopingFootGroundedSettings(AnimationClip clip)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.loopBlend = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = false;
            settings.heightFromFeet = true;
            settings.keepOriginalPositionXZ = true;
            settings.startTime = 0f;
            settings.stopTime = CycleDuration;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        private static void EnsureParameter(
            AnimatorController controller,
            string name,
            AnimatorControllerParameterType type,
            float defaultFloat)
        {
            AnimatorControllerParameter[] parameters = controller.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == name)
                {
                    return;
                }
            }

            controller.AddParameter(new AnimatorControllerParameter
            {
                name = name,
                type = type,
                defaultFloat = defaultFloat
            });
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string stateName)
        {
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                if (states[i].state != null && states[i].state.name == stateName)
                {
                    return states[i].state;
                }
            }

            return null;
        }

        private static void RemoveTransitionsTo(AnimatorState state, string destinationName)
        {
            AnimatorStateTransition[] transitions = state.transitions;
            for (int i = transitions.Length - 1; i >= 0; i--)
            {
                if (transitions[i].destinationState != null &&
                    transitions[i].destinationState.name == destinationName)
                {
                    state.RemoveTransition(transitions[i]);
                }
            }
        }

        private static AnimationClip LoadFirstAnimationClip(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                return null;
            }

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                {
                    return clip;
                }
            }

            return null;
        }

        private static void SaveOrReplaceClip(AnimationClip clip, string assetPath)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(clip, assetPath);
            }
        }
    }
}
