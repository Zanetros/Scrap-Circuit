#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PlayerRoboticIdleTests
    {
        private const string RoboticIdleClipPath = "Assets/_Project/Art/Animations/Player/Player_Idle_Robotic.anim";
        private const string ControllerPath = "Assets/_Project/Art/Animations/Player/AC_Player.controller";
        private const float ExpectedDuration = 5.0f;

        [Test]
        public void RoboticIdleClip_ExistsLoopsSeamlesslyWithZeroBreathingOrBouncing()
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RoboticIdleClipPath);
            Assert.IsNotNull(clip, $"Expected robotic idle clip at {RoboticIdleClipPath}");

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            Assert.IsTrue(settings.loopTime, "Robotic idle clip must loop.");
            Assert.IsTrue(settings.heightFromFeet, "Robotic idle clip must stay grounded via heightFromFeet.");
            Assert.AreEqual(ExpectedDuration, clip.length, 0.02f, "Robotic idle clip should use a 5.0s cycle.");

            Dictionary<string, AnimationCurve> curves = LoadHumanoidCurves(clip);
            Assert.IsTrue(curves.Count > 20, "Robotic idle clip must preserve humanoid curves.");

            foreach (KeyValuePair<string, AnimationCurve> kvp in curves)
            {
                float startVal = kvp.Value.Evaluate(0f);
                float endVal = kvp.Value.Evaluate(clip.length);
                Assert.AreEqual(startVal, endVal, 0.001f, $"Curve '{kvp.Key}' must loop seamlessly.");
            }

            AssertCurveRange(curves, "RootT.x", 0f, 0.001f);
            AssertCurveRange(curves, "RootT.y", 0f, 0.001f);
            AssertCurveRange(curves, "RootT.z", 0f, 0.001f);
            AssertCurveRange(curves, "LeftFootT.y", 0f, 0.001f);
            AssertCurveRange(curves, "RightFootT.y", 0f, 0.001f);
            AssertCurveRange(curves, "Left Lower Leg Stretch", 0f, 0.001f);
            AssertCurveRange(curves, "Right Lower Leg Stretch", 0f, 0.001f);
            AssertCurveRange(curves, "Spine Front-Back", 0f, 0.001f);
            AssertCurveRange(curves, "Chest Front-Back", 0f, 0.001f);
            AssertCurveRange(curves, "UpperChest Front-Back", 0f, 0.001f);
        }

        [Test]
        public void RoboticIdleClip_HasDeliberateHeadScanAndArmMicroAdjustments()
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RoboticIdleClipPath);
            Assert.IsNotNull(clip);

            Dictionary<string, AnimationCurve> curves = LoadHumanoidCurves(clip);

            AssertCurveRange(curves, "Head Turn Left-Right", 0.30f, 0.50f);
            AssertCurveRange(curves, "Left Forearm Stretch", 0.04f, 0.12f);
            AssertCurveRange(curves, "Right Forearm Stretch", 0.04f, 0.12f);

            AnimationCurve headTurn = curves["Head Turn Left-Right"];
            float headNeutral = headTurn.Evaluate(0f);
            Assert.Greater(headTurn.Evaluate(1.30f) - headNeutral, 0.15f, "Head should hold a calm right scan.");
            Assert.Less(headTurn.Evaluate(3.50f) - headNeutral, -0.15f, "Head should hold a calm left scan.");
            Assert.AreEqual(headNeutral, headTurn.Evaluate(2.45f), 0.01f, "Head should lock back to neutral between scans.");
        }

        [Test]
        public void PlayerAnimatorController_UsesRoboticIdleInLocomotionAndTurnInPlace()
        {
            AnimationClip roboticIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>(RoboticIdleClipPath);
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.IsNotNull(roboticIdle);
            Assert.IsNotNull(controller);

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
            AnimatorState locomotionState = FindState(rootSm, "Locomotion");
            AnimatorState turnState = FindState(rootSm, "TurnInPlace");

            Assert.IsNotNull(locomotionState);
            Assert.IsNotNull(turnState);

            BlendTree locomotionTree = locomotionState.motion as BlendTree;
            BlendTree turnTree = turnState.motion as BlendTree;
            Assert.IsNotNull(locomotionTree);
            Assert.IsNotNull(turnTree);

            bool foundInLocomotion = false;
            ChildMotion[] locoChildren = locomotionTree.children;
            for (int i = 0; i < locoChildren.Length; i++)
            {
                if (locoChildren[i].position.sqrMagnitude < 0.0001f)
                {
                    Assert.AreSame(roboticIdle, locoChildren[i].motion, "Locomotion center motion must be Player_Idle_Robotic.");
                    foundInLocomotion = true;
                }
            }

            bool foundInTurn = false;
            ChildMotion[] turnChildren = turnTree.children;
            for (int i = 0; i < turnChildren.Length; i++)
            {
                if (Mathf.Abs(turnChildren[i].threshold) < 0.0001f)
                {
                    Assert.AreSame(roboticIdle, turnChildren[i].motion, "TurnInPlace center motion must be Player_Idle_Robotic.");
                    foundInTurn = true;
                }
            }

            Assert.IsTrue(foundInLocomotion);
            Assert.IsTrue(foundInTurn);
        }

        private static Dictionary<string, AnimationCurve> LoadHumanoidCurves(AnimationClip clip)
        {
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            Dictionary<string, AnimationCurve> curves = new Dictionary<string, AnimationCurve>(bindings.Length);
            for (int i = 0; i < bindings.Length; i++)
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, bindings[i]);
                if (curve != null)
                {
                    curves[bindings[i].propertyName] = curve;
                }
            }

            return curves;
        }

        private static void AssertCurveRange(
            Dictionary<string, AnimationCurve> curves,
            string prop,
            float expectedMinRange,
            float expectedMaxRange)
        {
            Assert.IsTrue(curves.TryGetValue(prop, out AnimationCurve curve), $"Missing curve '{prop}'.");
            float min = float.PositiveInfinity;
            float max = float.NegativeInfinity;
            for (int i = 0; i <= 150; i++)
            {
                float t = (i / 150f) * ExpectedDuration;
                float v = curve.Evaluate(t);
                if (v < min) min = v;
                if (v > max) max = v;
            }

            float range = max - min;
            Assert.GreaterOrEqual(range, expectedMinRange, $"Curve '{prop}' range {range:F4} below expected min {expectedMinRange:F4}.");
            Assert.LessOrEqual(range, expectedMaxRange, $"Curve '{prop}' range {range:F4} above expected max {expectedMaxRange:F4}.");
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
    }
}
#endif
