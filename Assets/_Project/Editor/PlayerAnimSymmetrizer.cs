using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    public static class PlayerAnimSymmetrizer
    {
        public const string SourceRunPath = "Assets/_Project/Art/Animations/Player/Player_Running.fbx";
        public const string ForwardClipPath = "Assets/_Project/Art/Animations/Player/Player_Running_Forward.anim";
        public const string ControllerPath = "Assets/_Project/Art/Animations/Player/AC_Player.controller";

        private static readonly string[] CenterZeroMeanMuscles =
        {
            "Spine Left-Right",
            "Spine Twist Left-Right",
            "Chest Left-Right",
            "Chest Twist Left-Right",
            "UpperChest Left-Right",
            "UpperChest Twist Left-Right",
            "Neck Tilt Left-Right",
            "Neck Turn Left-Right",
            "Head Tilt Left-Right",
            "Head Turn Left-Right"
        };

        private static readonly string[] PairedLimbSuffixes =
        {
            "Upper Leg Front-Back",
            "Upper Leg In-Out",
            "Upper Leg Twist In-Out",
            "Lower Leg Stretch",
            "Lower Leg Twist In-Out",
            "Foot Up-Down",
            "Foot Twist In-Out",
            "Shoulder Down-Up",
            "Shoulder Front-Back",
            "Arm Down-Up",
            "Arm Front-Back",
            "Arm Twist In-Out",
            "Forearm Stretch",
            "Forearm Twist In-Out",
            "Hand Down-Up",
            "Hand In-Out"
        };

        [MenuItem("Tools/Scrap Circuit/Center & Symmetrize Player Run Animations")]
        public static void CenterAndRebuildRunAnimations()
        {
            AnimationClip rawRun = LoadFirstAnimationClip(SourceRunPath);
            if (rawRun == null)
            {
                Debug.LogError($"[PlayerAnimSymmetrizer] Could not load run clip from {SourceRunPath}");
                return;
            }

            AnimationClip centeredForward = BuildAndSaveCenteredForwardClip(rawRun);
            PlayerDirectionalAnimGenerator.DirectionalClips directional =
                PlayerDirectionalAnimGenerator.GenerateDirectionalClips(centeredForward);

            UpdateControllerLocomotionMotions(centeredForward, directional);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PlayerAnimSymmetrizer] Centered & symmetrized Forward, Backward, Left, and Right run clips and updated {ControllerPath}.");
        }

        public static AnimationClip BuildAndSaveCenteredForwardClip(AnimationClip sourceRun)
        {
            if (sourceRun == null)
            {
                throw new ArgumentNullException(nameof(sourceRun));
            }

            AnimationClip centered = BuildCenteredForwardClip(sourceRun);
            SaveOrReplaceClip(centered, ForwardClipPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(ForwardClipPath);
        }

        private static AnimationClip BuildCenteredForwardClip(AnimationClip source)
        {
            AnimationClip clip = new AnimationClip
            {
                name = "Player_Running_Forward",
                frameRate = source.frameRate > 0f ? source.frameRate : 30f
            };

            float duration = Mathf.Max(0.01f, source.length);
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(source);
            Dictionary<string, EditorCurveBinding> bindingMap = new Dictionary<string, EditorCurveBinding>(bindings.Length);
            Dictionary<string, AnimationCurve> curveMap = new Dictionary<string, AnimationCurve>(bindings.Length);

            for (int i = 0; i < bindings.Length; i++)
            {
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(source, bindings[i]);
                if (srcCurve == null) continue;
                bindingMap[bindings[i].propertyName] = bindings[i];
                curveMap[bindings[i].propertyName] = new AnimationCurve(srcCurve.keys);
            }

            ZeroCurveIfPresent(curveMap, "RootT.x");
            ZeroCurveIfPresent(curveMap, "RootT.z");
            CenterRootQuaternion(curveMap, duration);
            CenterFootTrackBias(curveMap, duration);

            for (int i = 0; i < CenterZeroMeanMuscles.Length; i++)
            {
                string prop = CenterZeroMeanMuscles[i];
                if (curveMap.TryGetValue(prop, out AnimationCurve c))
                {
                    float mean = SampleMean(c, duration);
                    ShiftCurve(c, -mean, true);
                }
            }

            for (int i = 0; i < PairedLimbSuffixes.Length; i++)
            {
                string suffix = PairedLimbSuffixes[i];
                string leftProp = "Left " + suffix;
                string rightProp = "Right " + suffix;
                if (!curveMap.TryGetValue(leftProp, out AnimationCurve leftCurve) ||
                    !curveMap.TryGetValue(rightProp, out AnimationCurve rightCurve))
                {
                    continue;
                }

                float leftMean = SampleMean(leftCurve, duration);
                float rightMean = SampleMean(rightCurve, duration);
                float targetMean = 0.5f * (leftMean + rightMean);
                if (suffix == "Upper Leg In-Out")
                {
                    targetMean = Mathf.Min(targetMean, 0.24f);
                }

                ShiftCurve(leftCurve, targetMean - leftMean, true);
                ShiftCurve(rightCurve, targetMean - rightMean, true);
            }

            foreach (KeyValuePair<string, AnimationCurve> kvp in curveMap)
            {
                AnimationUtility.SetEditorCurve(clip, bindingMap[kvp.Key], kvp.Value);
            }

            ApplyLoopSettings(clip, source);
            return clip;
        }

        private static void CenterRootQuaternion(Dictionary<string, AnimationCurve> curveMap, float duration)
        {
            if (!curveMap.TryGetValue("RootQ.x", out AnimationCurve qx) ||
                !curveMap.TryGetValue("RootQ.y", out AnimationCurve qy) ||
                !curveMap.TryGetValue("RootQ.z", out AnimationCurve qz) ||
                !curveMap.TryGetValue("RootQ.w", out AnimationCurve qw))
            {
                return;
            }

            const int samples = 32;
            float sumYaw = 0f;
            float sumRoll = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (i / (float)samples) * duration;
                Quaternion q = new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t)).normalized;
                Vector3 euler = q.eulerAngles;
                sumYaw += Mathf.DeltaAngle(0f, euler.y);
                sumRoll += Mathf.DeltaAngle(0f, euler.z);
            }

            float avgYaw = sumYaw / samples;
            float avgRoll = sumRoll / samples;
            Quaternion correction = Quaternion.Euler(0f, -avgYaw, -avgRoll);

            Keyframe[] srcKeys = qx.keys;
            if (srcKeys.Length == 0) return;

            Keyframe[] nx = new Keyframe[srcKeys.Length];
            Keyframe[] ny = new Keyframe[srcKeys.Length];
            Keyframe[] nz = new Keyframe[srcKeys.Length];
            Keyframe[] nw = new Keyframe[srcKeys.Length];

            Quaternion prev = Quaternion.identity;
            for (int i = 0; i < srcKeys.Length; i++)
            {
                float t = srcKeys[i].time;
                Quaternion q = new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t)).normalized;
                Quaternion aligned = (correction * q).normalized;

                if (i > 0 && Quaternion.Dot(prev, aligned) < 0f)
                {
                    aligned = new Quaternion(-aligned.x, -aligned.y, -aligned.z, -aligned.w);
                }

                prev = aligned;
                nx[i] = new Keyframe(t, aligned.x);
                ny[i] = new Keyframe(t, aligned.y);
                nz[i] = new Keyframe(t, aligned.z);
                nw[i] = new Keyframe(t, aligned.w);
            }

            curveMap["RootQ.x"] = SmoothCurve(nx);
            curveMap["RootQ.y"] = SmoothCurve(ny);
            curveMap["RootQ.z"] = SmoothCurve(nz);
            curveMap["RootQ.w"] = SmoothCurve(nw);
        }

        private static void CenterFootTrackBias(Dictionary<string, AnimationCurve> curveMap, float duration)
        {
            if (curveMap.TryGetValue("LeftFootT.x", out AnimationCurve lx) &&
                curveMap.TryGetValue("RightFootT.x", out AnimationCurve rx))
            {
                float midX = 0.5f * (SampleMean(lx, duration) + SampleMean(rx, duration));
                ShiftCurve(lx, -midX, false);
                ShiftCurve(rx, -midX, false);
            }

            if (curveMap.TryGetValue("LeftFootT.z", out AnimationCurve lz) &&
                curveMap.TryGetValue("RightFootT.z", out AnimationCurve rz))
            {
                float leftMean = SampleMean(lz, duration);
                float rightMean = SampleMean(rz, duration);
                float targetZ = 0.5f * (leftMean + rightMean);
                ShiftCurve(lz, targetZ - leftMean, false);
                ShiftCurve(rz, targetZ - rightMean, false);
            }
        }

        private static void UpdateControllerLocomotionMotions(
            AnimationClip centeredForward,
            PlayerDirectionalAnimGenerator.DirectionalClips directional)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null || controller.layers == null || controller.layers.Length == 0)
            {
                return;
            }

            ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
            for (int i = 0; i < states.Length; i++)
            {
                if (states[i].state == null || states[i].state.name != "Locomotion") continue;
                if (!(states[i].state.motion is BlendTree tree)) continue;

                ChildMotion[] children = tree.children;
                for (int c = 0; c < children.Length; c++)
                {
                    Vector2 pos = children[c].position;
                    if (pos.y > 0.5f) children[c].motion = centeredForward;
                    else if (pos.y < -0.5f) children[c].motion = directional.Backward;
                    else if (pos.x < -0.5f) children[c].motion = directional.Left;
                    else if (pos.x > 0.5f) children[c].motion = directional.Right;
                }

                tree.children = children;
                EditorUtility.SetDirty(tree);
                EditorUtility.SetDirty(controller);
                return;
            }
        }

        private static float SampleMean(AnimationCurve curve, float duration)
        {
            const int samples = 32;
            float sum = 0f;
            for (int i = 0; i < samples; i++)
            {
                sum += curve.Evaluate((i / (float)samples) * duration);
            }
            return sum / samples;
        }

        private static void ShiftCurve(AnimationCurve curve, float delta, bool clampUnit)
        {
            if (Mathf.Abs(delta) < 0.0001f) return;
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                float v = keys[i].value + delta;
                keys[i].value = clampUnit ? Mathf.Clamp(v, -1f, 1f) : v;
            }
            curve.keys = keys;
        }

        private static void ZeroCurveIfPresent(Dictionary<string, AnimationCurve> curveMap, string prop)
        {
            if (!curveMap.TryGetValue(prop, out AnimationCurve curve)) return;
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].value = 0f;
                keys[i].inTangent = 0f;
                keys[i].outTangent = 0f;
            }
            curve.keys = keys;
        }

        private static AnimationCurve SmoothCurve(Keyframe[] keys)
        {
            AnimationCurve curve = new AnimationCurve(keys);
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }

        private static void ApplyLoopSettings(AnimationClip clip, AnimationClip source)
        {
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(source);
            s.loopTime = true;
            s.loopBlend = true;
            s.loopBlendOrientation = true;
            s.loopBlendPositionY = true;
            s.loopBlendPositionXZ = true;
            s.keepOriginalOrientation = true;
            s.keepOriginalPositionY = false;
            s.heightFromFeet = true;
            s.keepOriginalPositionXZ = true;
            s.startTime = 0f;
            s.stopTime = Mathf.Max(0.01f, source.length);
            AnimationUtility.SetAnimationClipSettings(clip, s);
        }

        private static AnimationClip LoadFirstAnimationClip(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal)) return clip;
            }
            return null;
        }

        private static void SaveOrReplaceClip(AnimationClip clip, string assetPath)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (existing != null) { EditorUtility.CopySerialized(clip, existing); EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(clip, assetPath);
        }
    }
}
