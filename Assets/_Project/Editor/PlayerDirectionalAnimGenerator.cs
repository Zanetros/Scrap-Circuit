using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    public static class PlayerDirectionalAnimGenerator
    {
        public const string BackwardClipPath = "Assets/_Project/Art/Animations/Player/Player_Running_Backward.anim";
        public const string LeftClipPath = "Assets/_Project/Art/Animations/Player/Player_Running_Left.anim";
        public const string RightClipPath = "Assets/_Project/Art/Animations/Player/Player_Running_Right.anim";

        private const float StrafeYawDegrees = 62f;

        public readonly struct DirectionalClips
        {
            public readonly AnimationClip Backward;
            public readonly AnimationClip Left;
            public readonly AnimationClip Right;

            public DirectionalClips(AnimationClip backward, AnimationClip left, AnimationClip right)
            {
                Backward = backward;
                Left = left;
                Right = right;
            }
        }

        public static DirectionalClips GenerateDirectionalClips(AnimationClip sourceRunClip)
        {
            if (sourceRunClip == null)
            {
                throw new ArgumentNullException(nameof(sourceRunClip));
            }

            AnimationClip backward = BuildBackwardClip(sourceRunClip);
            AnimationClip left = BuildStrafeClip(sourceRunClip, -StrafeYawDegrees, "Player_Running_Left");
            AnimationClip right = BuildStrafeClip(sourceRunClip, StrafeYawDegrees, "Player_Running_Right");

            SaveOrReplaceClip(backward, BackwardClipPath);
            SaveOrReplaceClip(left, LeftClipPath);
            SaveOrReplaceClip(right, RightClipPath);

            AssetDatabase.SaveAssets();

            return new DirectionalClips(
                AssetDatabase.LoadAssetAtPath<AnimationClip>(BackwardClipPath),
                AssetDatabase.LoadAssetAtPath<AnimationClip>(LeftClipPath),
                AssetDatabase.LoadAssetAtPath<AnimationClip>(RightClipPath));
        }

        private static AnimationClip BuildBackwardClip(AnimationClip source)
        {
            AnimationClip clip = CreateBaseClip(source, "Player_Running_Backward");
            float duration = Mathf.Max(0.01f, source.length);
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(source);

            for (int i = 0; i < bindings.Length; i++)
            {
                EditorCurveBinding binding = bindings[i];
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(source, binding);
                if (srcCurve == null) continue;

                AnimationCurve dstCurve = ReverseCurve(srcCurve, duration);

                if (binding.propertyName == "RootT.x" || binding.propertyName == "RootT.z")
                {
                    ZeroCurve(dstCurve);
                }
                else if (binding.propertyName == "Spine Front-Back")
                {
                    OffsetCurve(dstCurve, -0.18f, -1f, 1f);
                }
                else if (binding.propertyName == "Chest Front-Back")
                {
                    OffsetCurve(dstCurve, -0.16f, -1f, 1f);
                }
                else if (binding.propertyName == "Head Nod Down-Up")
                {
                    OffsetCurve(dstCurve, 0.14f, -1f, 1f);
                }

                AnimationUtility.SetEditorCurve(clip, binding, dstCurve);
            }

            ApplyLoopingInPlaceSettings(clip, source);
            return clip;
        }

        private static AnimationClip BuildStrafeClip(AnimationClip source, float rootYawDegrees, string clipName)
        {
            AnimationClip clip = CreateBaseClip(source, clipName);
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(source);

            Dictionary<string, EditorCurveBinding> bindingMap = new Dictionary<string, EditorCurveBinding>();
            Dictionary<string, AnimationCurve> curveMap = new Dictionary<string, AnimationCurve>();

            for (int i = 0; i < bindings.Length; i++)
            {
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(source, bindings[i]);
                if (srcCurve == null) continue;

                AnimationCurve clone = CloneCurve(srcCurve);
                bindingMap[bindings[i].propertyName] = bindings[i];
                curveMap[bindings[i].propertyName] = clone;
            }

            if (curveMap.TryGetValue("RootT.x", out AnimationCurve rtx)) ZeroCurve(rtx);
            if (curveMap.TryGetValue("RootT.z", out AnimationCurve rtz)) ZeroCurve(rtz);

            RotateRootQuaternionCurves(curveMap, rootYawDegrees);

            // Counter-twist upper body so torso and visor keep facing forward toward aim direction
            float twistSign = -Mathf.Sign(rootYawDegrees);
            AddOrOffsetMuscle(clip, bindingMap, curveMap, "Spine Twist Left-Right", twistSign * 0.46f);
            AddOrOffsetMuscle(clip, bindingMap, curveMap, "Chest Twist Left-Right", twistSign * 0.46f);
            AddOrOffsetMuscle(clip, bindingMap, curveMap, "UpperChest Twist Left-Right", twistSign * 0.20f);
            AddOrOffsetMuscle(clip, bindingMap, curveMap, "Neck Turn Left-Right", twistSign * 0.28f);
            AddOrOffsetMuscle(clip, bindingMap, curveMap, "Head Turn Left-Right", twistSign * 0.28f);

            // Slightly calm front-back arm swing during tactical lateral strafe
            DampCurveAroundMean(curveMap, "Left Arm Front-Back", 0.65f);
            DampCurveAroundMean(curveMap, "Right Arm Front-Back", 0.65f);

            foreach (KeyValuePair<string, AnimationCurve> kvp in curveMap)
            {
                AnimationUtility.SetEditorCurve(clip, bindingMap[kvp.Key], kvp.Value);
            }

            ApplyLoopingInPlaceSettings(clip, source);
            return clip;
        }

        private static void RotateRootQuaternionCurves(Dictionary<string, AnimationCurve> curveMap, float yawDegrees)
        {
            if (!curveMap.TryGetValue("RootQ.x", out AnimationCurve qx) ||
                !curveMap.TryGetValue("RootQ.y", out AnimationCurve qy) ||
                !curveMap.TryGetValue("RootQ.z", out AnimationCurve qz) ||
                !curveMap.TryGetValue("RootQ.w", out AnimationCurve qw))
            {
                return;
            }

            Quaternion yawRot = Quaternion.Euler(0f, yawDegrees, 0f);
            Keyframe[] keys = qx.keys;
            if (keys.Length == 0) return;

            Keyframe[] nx = new Keyframe[keys.Length];
            Keyframe[] ny = new Keyframe[keys.Length];
            Keyframe[] nz = new Keyframe[keys.Length];
            Keyframe[] nw = new Keyframe[keys.Length];

            Quaternion prev = Quaternion.identity;
            for (int i = 0; i < keys.Length; i++)
            {
                float t = keys[i].time;
                Quaternion q = new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t)).normalized;
                Quaternion rotated = (yawRot * q).normalized;

                if (i > 0 && Quaternion.Dot(prev, rotated) < 0f)
                {
                    rotated = new Quaternion(-rotated.x, -rotated.y, -rotated.z, -rotated.w);
                }

                prev = rotated;
                nx[i] = new Keyframe(t, rotated.x);
                ny[i] = new Keyframe(t, rotated.y);
                nz[i] = new Keyframe(t, rotated.z);
                nw[i] = new Keyframe(t, rotated.w);
            }

            curveMap["RootQ.x"] = SmoothCurve(nx);
            curveMap["RootQ.y"] = SmoothCurve(ny);
            curveMap["RootQ.z"] = SmoothCurve(nz);
            curveMap["RootQ.w"] = SmoothCurve(nw);
        }

        private static void AddOrOffsetMuscle(
            AnimationClip clip,
            Dictionary<string, EditorCurveBinding> bindingMap,
            Dictionary<string, AnimationCurve> curveMap,
            string muscleName,
            float offset)
        {
            if (curveMap.TryGetValue(muscleName, out AnimationCurve existing))
            {
                OffsetCurve(existing, offset, -1f, 1f);
                return;
            }

            EditorCurveBinding binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), muscleName);
            AnimationCurve constant = AnimationCurve.Linear(0f, Mathf.Clamp(offset, -1f, 1f), Mathf.Max(0.01f, clip.length), Mathf.Clamp(offset, -1f, 1f));
            bindingMap[muscleName] = binding;
            curveMap[muscleName] = constant;
        }

        private static void DampCurveAroundMean(Dictionary<string, AnimationCurve> curveMap, string propertyName, float scale)
        {
            if (!curveMap.TryGetValue(propertyName, out AnimationCurve curve)) return;
            Keyframe[] keys = curve.keys;
            if (keys.Length == 0) return;

            float sum = 0f;
            for (int i = 0; i < keys.Length; i++) sum += keys[i].value;
            float mean = sum / keys.Length;

            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].value = Mathf.Clamp(mean + (keys[i].value - mean) * scale, -1f, 1f);
                keys[i].inTangent *= scale;
                keys[i].outTangent *= scale;
            }

            curve.keys = keys;
        }

        private static AnimationClip CreateBaseClip(AnimationClip source, string clipName)
        {
            AnimationClip clip = new AnimationClip
            {
                name = clipName,
                frameRate = source.frameRate > 0f ? source.frameRate : 30f
            };
            return clip;
        }

        private static void ApplyLoopingInPlaceSettings(AnimationClip clip, AnimationClip source)
        {
            AnimationClipSettings srcSettings = AnimationUtility.GetAnimationClipSettings(source);
            srcSettings.loopTime = true;
            srcSettings.loopBlend = true;
            srcSettings.loopBlendOrientation = true;
            srcSettings.loopBlendPositionY = true;
            srcSettings.loopBlendPositionXZ = true;
            srcSettings.keepOriginalOrientation = true;
            srcSettings.keepOriginalPositionY = false;
            srcSettings.heightFromFeet = true;
            srcSettings.keepOriginalPositionXZ = true;
            srcSettings.startTime = 0f;
            srcSettings.stopTime = Mathf.Max(0.01f, source.length);
            AnimationUtility.SetAnimationClipSettings(clip, srcSettings);
        }

        private static AnimationCurve ReverseCurve(AnimationCurve source, float duration)
        {
            Keyframe[] srcKeys = source.keys;
            Keyframe[] dstKeys = new Keyframe[srcKeys.Length];

            for (int i = 0; i < srcKeys.Length; i++)
            {
                Keyframe k = srcKeys[srcKeys.Length - 1 - i];
                Keyframe rev = new Keyframe(
                    Mathf.Max(0f, duration - k.time),
                    k.value,
                    -k.outTangent,
                    -k.inTangent,
                    k.outWeight,
                    k.inWeight)
                {
                    weightedMode = k.weightedMode
                };
                dstKeys[i] = rev;
            }

            return new AnimationCurve(dstKeys);
        }

        private static AnimationCurve CloneCurve(AnimationCurve source)
        {
            return new AnimationCurve(source.keys);
        }

        private static void ZeroCurve(AnimationCurve curve)
        {
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].value = 0f;
                keys[i].inTangent = 0f;
                keys[i].outTangent = 0f;
            }

            curve.keys = keys;
        }

        private static void OffsetCurve(AnimationCurve curve, float delta, float min, float max)
        {
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].value = Mathf.Clamp(keys[i].value + delta, min, max);
            }

            curve.keys = keys;
        }

        private static AnimationCurve SmoothCurve(Keyframe[] keys)
        {
            AnimationCurve curve = new AnimationCurve(keys);
            for (int i = 0; i < curve.length; i++)
            {
                curve.SmoothTangents(i, 0f);
            }

            return curve;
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
