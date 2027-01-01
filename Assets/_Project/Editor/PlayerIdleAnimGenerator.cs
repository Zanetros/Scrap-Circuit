using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    [InitializeOnLoad]
    public static class PlayerIdleAnimGenerator
    {
        public const string SourceIdleFbxPath = "Assets/_Project/Art/Animations/Player/Player_Idle.fbx";
        public const string RoboticIdleClipPath = "Assets/_Project/Art/Animations/Player/Player_Idle_Robotic.anim";
        public const string ControllerPath = "Assets/_Project/Art/Animations/Player/AC_Player.controller";

        public const float LoopDuration = PlayerRoboticIdleCurves.LoopDuration;
        public const float SampleRate = 60f;
        private const int SampleSteps = 300;
        private const int MeanSampleCount = 60;
        private const int CurrentClipRevision = 2;
        private const string RevisionPrefKey = "ScrapCircuit.PlayerRoboticIdleRevision";

        private const string LocomotionStateName = "Locomotion";
        private const string TurnStateName = "TurnInPlace";

        static PlayerIdleAnimGenerator()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += EnsureRoboticIdleUpToDate;
        }

        private static void EnsureRoboticIdleUpToDate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            bool hasClip = File.Exists(RoboticIdleClipPath);
            int savedRevision = EditorPrefs.GetInt(RevisionPrefKey, 0);
            if (hasClip && savedRevision >= CurrentClipRevision)
            {
                return;
            }

            GenerateRoboticIdleAndUpdateController();
        }

        [MenuItem("Tools/Scrap Circuit/Generate Robotic Idle Animation")]
        public static void GenerateRoboticIdleAndUpdateController()
        {
            AnimationClip roboticIdle = LoadOrGenerateRoboticIdleClip(forceRebuild: true);
            if (roboticIdle == null)
            {
                Debug.LogError($"[PlayerIdleAnimGenerator] Could not generate robotic idle clip from {SourceIdleFbxPath}.");
                return;
            }

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"[PlayerIdleAnimGenerator] AnimatorController not found at {ControllerPath}.");
                return;
            }

            int replacedCount = ReplaceIdleMotionInController(controller, roboticIdle);
            PlayerTurnAnimGenerator.AttachTurnInPlaceToController(controller, roboticIdle);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorPrefs.SetInt(RevisionPrefKey, CurrentClipRevision);
            Debug.Log($"[PlayerIdleAnimGenerator] Generated {RoboticIdleClipPath} (rev {CurrentClipRevision}) and updated {replacedCount} idle slot(s) in {ControllerPath}.");
        }

        public static AnimationClip LoadOrGenerateRoboticIdleClip(bool forceRebuild = false)
        {
            if (!forceRebuild)
            {
                AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(RoboticIdleClipPath);
                if (existing != null)
                {
                    return existing;
                }
            }

            AnimationClip sourceIdle = LoadFirstAnimationClip(SourceIdleFbxPath);
            return sourceIdle != null ? GenerateRoboticIdleClip(sourceIdle) : null;
        }

        public static AnimationClip GenerateRoboticIdleClip(AnimationClip sourceIdle)
        {
            if (sourceIdle == null)
            {
                throw new ArgumentNullException(nameof(sourceIdle));
            }

            AnimationClip clip = BuildRoboticIdleClip(sourceIdle);
            SaveOrReplaceClip(clip, RoboticIdleClipPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(RoboticIdleClipPath);
        }

        public static int ReplaceIdleMotionInController(AnimatorController controller, AnimationClip roboticIdle)
        {
            if (controller == null || roboticIdle == null)
            {
                return 0;
            }

            int replaced = 0;
            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;

            AnimatorState locomotionState = FindState(rootSm, LocomotionStateName);
            if (locomotionState != null && locomotionState.motion is BlendTree locomotionTree)
            {
                replaced += ReplaceBlendTreeChildAtPosition(locomotionTree, Vector2.zero, roboticIdle);
            }

            AnimatorState turnState = FindState(rootSm, TurnStateName);
            if (turnState != null && turnState.motion is BlendTree turnTree)
            {
                replaced += ReplaceBlendTreeChildAtThreshold(turnTree, 0f, roboticIdle);
            }

            EditorUtility.SetDirty(controller);
            return replaced;
        }

        private static AnimationClip BuildRoboticIdleClip(AnimationClip sourceIdle)
        {
            AnimationClip clip = new AnimationClip
            {
                name = "Player_Idle_Robotic",
                frameRate = SampleRate
            };

            Dictionary<string, float> baseValues = ExtractNeutralBasePose(sourceIdle);
            float[] times = new float[SampleSteps + 1];
            for (int i = 0; i <= SampleSteps; i++)
            {
                times[i] = (i / (float)SampleSteps) * LoopDuration;
            }

            foreach (KeyValuePair<string, float> kvp in baseValues)
            {
                string prop = kvp.Key;
                float baseVal = kvp.Value;

                if (prop == "RootT.x" || prop == "RootT.z")
                {
                    SetHumanoidCurve(clip, prop, CreateConstantCurve(0f));
                }
                else if (prop == "RootT.y")
                {
                    SetHumanoidCurve(clip, prop, BuildRootHeightCurve(baseVal, times));
                }
                else if (PlayerRoboticIdleCurves.IsRoboticAnimatedMuscle(prop))
                {
                    SetHumanoidCurve(clip, prop, BuildRoboticMuscleCurve(prop, baseVal, times));
                }
                else
                {
                    SetHumanoidCurve(clip, prop, CreateConstantCurve(baseVal));
                }
            }

            ApplyLoopingFootGroundedSettings(clip);
            return clip;
        }

        private static Dictionary<string, float> ExtractNeutralBasePose(AnimationClip sourceIdle)
        {
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(sourceIdle);
            Dictionary<string, float> baseValues = new Dictionary<string, float>(bindings.Length);
            float duration = Mathf.Max(0.01f, sourceIdle.length);
            float quatSampleTime = Mathf.Min(0.1f, duration * 0.25f);

            for (int i = 0; i < bindings.Length; i++)
            {
                EditorCurveBinding binding = bindings[i];
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(sourceIdle, binding);
                if (srcCurve == null)
                {
                    continue;
                }

                string prop = binding.propertyName;
                baseValues[prop] = IsQuaternionComponent(prop)
                    ? srcCurve.Evaluate(quatSampleTime)
                    : SampleMean(srcCurve, duration);
            }

            NormalizeQuaternionGroup(baseValues, "RootQ");
            NormalizeQuaternionGroup(baseValues, "LeftFootQ");
            NormalizeQuaternionGroup(baseValues, "RightFootQ");
            NormalizeQuaternionGroup(baseValues, "LeftHandQ");
            NormalizeQuaternionGroup(baseValues, "RightHandQ");
            return baseValues;
        }

        private static AnimationCurve BuildRootHeightCurve(float baseHeight, float[] times)
        {
            Keyframe[] keys = new Keyframe[times.Length];
            for (int i = 0; i < times.Length; i++)
            {
                float t = times[i];
                keys[i] = new Keyframe(t, baseHeight + PlayerRoboticIdleCurves.EvaluateRootHeightDelta(t));
            }

            return BuildMechanicalLoopCurve(keys);
        }

        private static AnimationCurve BuildRoboticMuscleCurve(string prop, float baseVal, float[] times)
        {
            Keyframe[] keys = new Keyframe[times.Length];
            float clampMin = Mathf.Min(-1f, baseVal);
            float clampMax = Mathf.Max(1f, baseVal);

            for (int i = 0; i < times.Length; i++)
            {
                float t = times[i];
                float delta = PlayerRoboticIdleCurves.EvaluateMuscleDelta(prop, t);
                keys[i] = new Keyframe(t, Mathf.Clamp(baseVal + delta, clampMin, clampMax));
            }

            return BuildMechanicalLoopCurve(keys);
        }

        private static bool IsQuaternionComponent(string prop)
        {
            return prop.EndsWith("Q.x", StringComparison.Ordinal)
                || prop.EndsWith("Q.y", StringComparison.Ordinal)
                || prop.EndsWith("Q.z", StringComparison.Ordinal)
                || prop.EndsWith("Q.w", StringComparison.Ordinal);
        }

        private static void NormalizeQuaternionGroup(Dictionary<string, float> values, string prefix)
        {
            string kx = prefix + ".x";
            string ky = prefix + ".y";
            string kz = prefix + ".z";
            string kw = prefix + ".w";
            if (!values.TryGetValue(kx, out float x) ||
                !values.TryGetValue(ky, out float y) ||
                !values.TryGetValue(kz, out float z) ||
                !values.TryGetValue(kw, out float w))
            {
                return;
            }

            float mag = Mathf.Sqrt(x * x + y * y + z * z + w * w);
            if (mag < 0.0001f)
            {
                values[kx] = 0f;
                values[ky] = 0f;
                values[kz] = 0f;
                values[kw] = 1f;
                return;
            }

            values[kx] = x / mag;
            values[ky] = y / mag;
            values[kz] = z / mag;
            values[kw] = w / mag;
        }

        private static float SampleMean(AnimationCurve curve, float duration)
        {
            float sum = 0f;
            for (int i = 0; i < MeanSampleCount; i++)
            {
                sum += curve.Evaluate((i / (float)MeanSampleCount) * duration);
            }

            return sum / MeanSampleCount;
        }

        private static AnimationCurve CreateConstantCurve(float value)
        {
            AnimationCurve curve = AnimationCurve.Linear(0f, value, LoopDuration, value);
            SetAllTangentsLinear(curve);
            return curve;
        }

        private static AnimationCurve BuildMechanicalLoopCurve(Keyframe[] keys)
        {
            if (keys.Length >= 2)
            {
                keys[keys.Length - 1].value = keys[0].value;
            }

            AnimationCurve curve = new AnimationCurve(keys);
            SetAllTangentsLinear(curve);
            return curve;
        }

        private static void SetAllTangentsLinear(AnimationCurve curve)
        {
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
        }

        private static void SetHumanoidCurve(AnimationClip clip, string propName, AnimationCurve curve)
        {
            EditorCurveBinding binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), propName);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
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
            settings.stopTime = LoopDuration;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        private static int ReplaceBlendTreeChildAtPosition(BlendTree tree, Vector2 targetPos, Motion replacement)
        {
            ChildMotion[] children = tree.children;
            int replaced = 0;
            for (int i = 0; i < children.Length; i++)
            {
                if ((children[i].position - targetPos).sqrMagnitude < 0.0001f)
                {
                    children[i].motion = replacement;
                    replaced++;
                }
            }

            if (replaced > 0)
            {
                tree.children = children;
                EditorUtility.SetDirty(tree);
            }

            return replaced;
        }

        private static int ReplaceBlendTreeChildAtThreshold(BlendTree tree, float targetThreshold, Motion replacement)
        {
            ChildMotion[] children = tree.children;
            int replaced = 0;
            for (int i = 0; i < children.Length; i++)
            {
                if (Mathf.Abs(children[i].threshold - targetThreshold) < 0.0001f)
                {
                    children[i].motion = replacement;
                    replaced++;
                }
            }

            if (replaced > 0)
            {
                tree.children = children;
                EditorUtility.SetDirty(tree);
            }

            return replaced;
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
