using System;
using System.Collections.Generic;
using System.IO;
using ScrapCircuit.Character;
using ScrapCircuit.Circuit;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScrapCircuit.Editor
{
    public static class PlayerModelSetupTool
    {
        private const string PlayerModelPath = "Assets/_Project/Art/Models/Player/Player_Model.fbx";
        private const string IdleAnimPath = "Assets/_Project/Art/Animations/Player/Player_Idle.fbx";
        private const string RunAnimPath = "Assets/_Project/Art/Animations/Player/Player_Running.fbx";
        private const string LeftDashAnimPath = "Assets/_Project/Art/Animations/Player/Player_left_dash.fbx";
        private const string RightDashAnimPath = "Assets/_Project/Art/Animations/Player/Player_right_dash.fbx";
        private const string ControllerPath = "Assets/_Project/Art/Animations/Player/AC_Player.controller";
        private const string VisualInstanceName = "PlayerModelVisual";

        private static readonly string[] TargetScenes =
        {
            "Assets/_Project/Scenes/MainHub.unity",
            "Assets/_Project/Scenes/Stage_Factory.unity",
            "Assets/_Project/Scenes/Gym_Greybox.unity"
        };

        [MenuItem("Tools/Scrap Circuit/Setup Player Model & Animations")]
        public static void SetupPlayerModelAndAnimations()
        {
            if (!File.Exists(PlayerModelPath))
            {
                Debug.LogError($"[PlayerModelSetup] Model not found at {PlayerModelPath}");
                return;
            }

            ConfigureModelImporter(PlayerModelPath, null, false);
            PlayerMaterialSetupTool.SetupPlayerMaterial();
            Avatar playerAvatar = LoadAvatarFromAsset(PlayerModelPath);
            if (playerAvatar == null)
            {
                Debug.LogError($"[PlayerModelSetup] Could not extract Humanoid Avatar from {PlayerModelPath}");
                return;
            }

            ConfigureModelImporter(IdleAnimPath, playerAvatar, true);
            ConfigureModelImporter(RunAnimPath, playerAvatar, true);
            ConfigureModelImporter(LeftDashAnimPath, playerAvatar, false);
            ConfigureModelImporter(RightDashAnimPath, playerAvatar, false);

            AnimationClip rawIdleClip = LoadFirstAnimationClip(IdleAnimPath);
            AnimationClip runForwardClip = LoadFirstAnimationClip(RunAnimPath);
            if (rawIdleClip == null || runForwardClip == null)
            {
                Debug.LogError("[PlayerModelSetup] Failed to load Idle or Running AnimationClip.");
                return;
            }

            AnimationClip idleClip = PlayerIdleAnimGenerator.GenerateRoboticIdleClip(rawIdleClip);

            AnimationClip centeredForwardClip =
                PlayerAnimSymmetrizer.BuildAndSaveCenteredForwardClip(runForwardClip);

            PlayerDirectionalAnimGenerator.DirectionalClips directional =
                PlayerDirectionalAnimGenerator.GenerateDirectionalClips(centeredForwardClip);

            AnimatorController controller = BuildDirectionalAnimatorController(
                idleClip,
                centeredForwardClip,
                directional.Backward,
                directional.Left,
                directional.Right);

            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            if (modelPrefab == null)
            {
                Debug.LogError($"[PlayerModelSetup] Could not load GameObject from {PlayerModelPath}");
                return;
            }

            string previousScenePath = SceneManager.GetActiveScene().path;
            int updatedScenes = 0;

            for (int i = 0; i < TargetScenes.Length; i++)
            {
                string scenePath = TargetScenes[i];
                if (!File.Exists(scenePath))
                {
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                if (ApplyPlayerModelInScene(scene, modelPrefab, playerAvatar, controller))
                {
                    EditorSceneManager.SaveScene(scene);
                    updatedScenes++;
                }
            }

            if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PlayerModelSetup] Completed! Generated 3 directional run clips, updated {ControllerPath} (2D Aim-Relative Blend Tree), and updated {updatedScenes} scene(s).");
        }

        private static void ConfigureModelImporter(string assetPath, Avatar sourceAvatar, bool loopClip)
        {
            if (!File.Exists(assetPath))
            {
                return;
            }

            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.sourceAvatar = null;
            importer.autoGenerateAvatarMappingIfUnspecified = true;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            if (sourceAvatar != null)
            {
                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                {
                    clips = importer.defaultClipAnimations;
                }

                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        clips[i].loopTime = loopClip;
                        clips[i].lockRootRotation = true;
                        clips[i].lockRootHeightY = true;
                        clips[i].lockRootPositionXZ = true;
                        clips[i].keepOriginalOrientation = true;
                        clips[i].keepOriginalPositionY = false;
                        clips[i].heightFromFeet = true;
                        clips[i].keepOriginalPositionXZ = true;
                    }

                    importer.clipAnimations = clips;
                }
            }

            importer.SaveAndReimport();
        }

        private static Avatar LoadAvatarFromAsset(string assetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Avatar avatar)
                {
                    return avatar;
                }
            }

            return null;
        }

        private static AnimationClip LoadFirstAnimationClip(string assetPath)
        {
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

        private static AnimatorController BuildDirectionalAnimatorController(
            AnimationClip idleClip,
            AnimationClip forwardClip,
            AnimationClip backwardClip,
            AnimationClip leftClip,
            AnimationClip rightClip)
        {
            if (File.Exists(ControllerPath))
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "AnimSpeed",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            });

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
            AnimatorState locomotionState = controller.CreateBlendTreeInController("Locomotion", out BlendTree blendTree, 0);
            locomotionState.iKOnFeet = true;
            locomotionState.speedParameterActive = true;
            locomotionState.speedParameter = "AnimSpeed";
            rootSm.defaultState = locomotionState;

            blendTree.name = "AimRelativeLocomotion";
            blendTree.blendType = BlendTreeType.FreeformDirectional2D;
            blendTree.blendParameter = "MoveX";
            blendTree.blendParameterY = "MoveZ";
            blendTree.useAutomaticThresholds = false;

            blendTree.AddChild(idleClip, Vector2.zero);
            blendTree.AddChild(forwardClip, new Vector2(0f, 1f));
            blendTree.AddChild(backwardClip, new Vector2(0f, -1f));
            blendTree.AddChild(leftClip, new Vector2(-1f, 0f));
            blendTree.AddChild(rightClip, new Vector2(1f, 0f));

            PlayerTurnAnimGenerator.AttachTurnInPlaceToController(controller, idleClip);

            EditorUtility.SetDirty(blendTree);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static bool ApplyPlayerModelInScene(
            Scene scene,
            GameObject modelPrefab,
            Avatar playerAvatar,
            AnimatorController controller)
        {
            PlayerMotor motor = UnityEngine.Object.FindFirstObjectByType<PlayerMotor>();
            if (motor == null)
            {
                Debug.LogWarning($"[PlayerModelSetup] No PlayerMotor found in {scene.path}");
                return false;
            }

            GameObject playerGo = motor.gameObject;
            CharacterController cc = playerGo.GetComponent<CharacterController>();
            float targetHeight = cc != null && cc.height > 0.2f ? cc.height : 1.8f;

            if (cc != null)
            {
                Vector3 center = cc.center;
                center.y = PlayerMotor.ComputeGroundedControllerCenterY(cc.height, cc.skinWidth);
                cc.center = center;
            }

            Transform visualRoot = playerGo.transform.Find("VisualRoot");
            if (visualRoot == null)
            {
                visualRoot = playerGo.transform;
            }

            DisableGreyboxPrimitives(visualRoot);

            Transform existingVisual = visualRoot.Find(VisualInstanceName);
            if (existingVisual != null)
            {
                UnityEngine.Object.DestroyImmediate(existingVisual.gameObject);
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, visualRoot);
            instance.name = VisualInstanceName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            FitModelHeightAndGround(instance.transform, visualRoot.position.y, targetHeight);

            Animator animator = instance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = instance.AddComponent<Animator>();
            }

            animator.avatar = playerAvatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PlayerAnimationController animController = playerGo.GetComponent<PlayerAnimationController>();
            if (animController == null)
            {
                animController = playerGo.AddComponent<PlayerAnimationController>();
            }

            SerializedObject so = new SerializedObject(animController);
            so.FindProperty("motor").objectReferenceValue = motor;
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("visualRoot").objectReferenceValue = visualRoot;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (playerGo.TryGetComponent(out ChassisSocketSystem socketSystem))
            {
                ModularChassisPartController partCtrl = playerGo.GetComponent<ModularChassisPartController>() ?? playerGo.AddComponent<ModularChassisPartController>();
                SerializedObject partSo = new SerializedObject(partCtrl);
                partSo.FindProperty("socketSystem").objectReferenceValue = socketSystem;
                partSo.FindProperty("visualRoot").objectReferenceValue = visualRoot;
                partSo.ApplyModifiedPropertiesWithoutUndo();

                PlayerModularArmRigController rigCtrl = playerGo.GetComponent<PlayerModularArmRigController>() ?? playerGo.AddComponent<PlayerModularArmRigController>();
                SerializedObject rigSo = new SerializedObject(rigCtrl);
                rigSo.FindProperty("animator").objectReferenceValue = animator;
                rigSo.FindProperty("socketSystem").objectReferenceValue = socketSystem;
                rigSo.FindProperty("visualRoot").objectReferenceValue = visualRoot;
                rigSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(playerGo);
            Debug.Log($"[PlayerModelSetup] Applied {VisualInstanceName} (height={targetHeight:F2}u, scale={instance.transform.localScale.x:F2}) in {scene.name}.");
            return true;
        }

        private static void DisableGreyboxPrimitives(Transform visualRoot)
        {
            List<Transform> children = new List<Transform>();
            for (int i = 0; i < visualRoot.childCount; i++)
            {
                children.Add(visualRoot.GetChild(i));
            }

            for (int i = 0; i < children.Count; i++)
            {
                Transform child = children[i];
                if (child.name == VisualInstanceName)
                {
                    continue;
                }

                if (child.name.StartsWith("Socket_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (child.GetComponent<MeshRenderer>() != null || child.name == "CoreBody" || child.name == "Visor")
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private static void FitModelHeightAndGround(Transform modelTransform, float groundWorldY, float targetHeight)
        {
            if (!TryComputeExactMeshBounds(modelTransform, out Bounds bounds))
            {
                return;
            }

            float currentHeight = bounds.size.y;
            if (currentHeight > 0.0001f)
            {
                float uniformScale = targetHeight / currentHeight;
                modelTransform.localScale = Vector3.one * uniformScale;
            }

            if (TryComputeExactMeshBounds(modelTransform, out Bounds scaledBounds))
            {
                float deltaY = groundWorldY - scaledBounds.min.y;
                modelTransform.position += new Vector3(0f, deltaY, 0f);
            }
        }

        private static bool TryComputeExactMeshBounds(Transform root, out Bounds combined)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasAny = false;
            combined = new Bounds(root.position, Vector3.zero);
            Mesh bakedMesh = new Mesh();

            try
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;

                    if (r is SkinnedMeshRenderer smr)
                    {
                        smr.updateWhenOffscreen = true;
                        bakedMesh.Clear();
                        smr.BakeMesh(bakedMesh, true);
                        EncapsulateBakedVertices(bakedMesh, smr.transform, ref combined, ref hasAny);
                    }
                    else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    {
                        EncapsulateMeshVertices(mf.sharedMesh, r.transform, ref combined, ref hasAny);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bakedMesh);
            }

            return hasAny;
        }

        private static void EncapsulateBakedVertices(Mesh mesh, Transform meshTransform, ref Bounds combined, ref bool hasAny)
        {
            Vector3[] verts = mesh.vertices;
            Vector3 pos = meshTransform.position;
            Quaternion rot = meshTransform.rotation;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 worldPoint = pos + rot * verts[i];
                if (!hasAny)
                {
                    combined = new Bounds(worldPoint, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    combined.Encapsulate(worldPoint);
                }
            }
        }

        private static void EncapsulateMeshVertices(Mesh mesh, Transform meshTransform, ref Bounds combined, ref bool hasAny)
        {
            Vector3[] verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 worldPoint = meshTransform.TransformPoint(verts[i]);
                if (!hasAny)
                {
                    combined = new Bounds(worldPoint, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    combined.Encapsulate(worldPoint);
                }
            }
        }
    }
}
