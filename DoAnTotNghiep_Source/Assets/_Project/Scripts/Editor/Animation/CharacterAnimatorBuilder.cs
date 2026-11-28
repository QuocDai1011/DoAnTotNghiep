using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MushroomHollow.Editor.Animation
{
    /// <summary>
    /// Tạo Animator Controller cho nhân vật rig Medium của KayKit bằng code (không chỉnh tay),
    /// để có thể tạo lại bất cứ lúc nào và giải thích được trong báo cáo.
    /// 1) Bật lặp (loop) cho các clip đứng/đi/chạy trong file FBX animation.
    /// 2) Tạo controller: Locomotion (blend Idle → Run theo Speed), Dash, Attack1..3, Hit, Death, Revive,
    ///    và các state kỹ năng trong CharacterAnimator.ActionStates (Block, Slam, Shoot, BowDraw, Cast...).
    /// </summary>
    public static class CharacterAnimatorBuilder
    {
        private const string AnimRoot = "Assets/ThirdParty/KayKit/KayKit_Character_Animations_1.1/Animations/fbx/Rig_Medium/";
        public const string ControllerPath = "Assets/_Project/Art/Animations/AC_Character_Medium.controller";

        private static readonly HashSet<string> LoopClips = new()
        {
            "Idle_A", "Idle_B", "Running_A", "Running_B", "Walking_A", "Walking_B", "Walking_C", "Walking_Backwards",
            "Running_Strafe_Left", "Running_Strafe_Right", "Running_HoldingBow", "Running_HoldingRifle", "Sneaking",
            "Crouching", "Crawling", "Melee_2H_Idle", "Melee_Unarmed_Idle", "Melee_Blocking", "Ranged_Bow_Idle",
            "Ranged_Bow_Aiming_Idle", "Ranged_1H_Aiming", "Ranged_2H_Aiming", "Ranged_Magic_Spellcasting",
            "Skeletons_Idle", "Skeletons_Walking", "Lie_Idle", "Sit_Chair_Idle", "Sit_Floor_Idle", "Jump_Idle",
        };

        [MenuItem("Mushroom Hollow/Animation/Build Character Controller")]
        public static void BuildMenu()
        {
            string report = Build();
            Debug.Log("[CharacterAnimatorBuilder]\n" + report);
        }

        public static string Build()
        {
            var log = new System.Text.StringBuilder();
            log.AppendLine($"Loop clips updated in {EnsureLoopFlags()} file(s).");

            AnimationClip Clip(string file, string name)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(AnimRoot + file)
                    .OfType<AnimationClip>()
                    .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));
                if (clip == null) throw new System.Exception($"Không tìm thấy clip {name} trong {file}");
                return clip;
            }

            AnimationClip AnyClip(string name)
            {
                foreach (string path in Directory.GetFiles(AnimRoot, "*.fbx"))
                {
                    var clip = AssetDatabase.LoadAllAssetsAtPath(path.Replace('\\', '/'))
                        .OfType<AnimationClip>()
                        .FirstOrDefault(c => c.name == name);
                    if (clip != null) return clip;
                }
                throw new System.Exception("Không tìm thấy clip " + name);
            }

            const string basic = "Rig_Medium_MovementBasic.fbx";
            const string adv = "Rig_Medium_MovementAdvanced.fbx";
            const string melee = "Rig_Medium_CombatMelee.fbx";
            const string general = "Rig_Medium_General.fbx";
            const string special = "Rig_Medium_Special.fbx";

            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = "AttackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter(new AnimatorControllerParameter { name = "ActionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Locomotion: blend 1D theo Speed (0 = đứng, 0,45 = đi, 1 = chạy)
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip(general, "Idle_A"), 0f);
            tree.AddChild(Clip(basic, "Walking_A"), 0.45f);
            tree.AddChild(Clip(basic, "Running_A"), 1f);
            sm.defaultState = locomotion;

            AnimatorState Add(string stateName, AnimationClip clip, string speedParam, bool returnToLocomotion)
            {
                AnimatorState s = sm.AddState(stateName);
                s.motion = clip;
                if (speedParam != null) { s.speedParameter = speedParam; s.speedParameterActive = true; }
                if (returnToLocomotion)
                {
                    AnimatorStateTransition t = s.AddTransition(locomotion);
                    t.hasExitTime = true;
                    t.exitTime = 0.85f;
                    t.hasFixedDuration = true;
                    t.duration = 0.12f;
                }
                return s;
            }

            Add("Dash", Clip(adv, "Dodge_Forward"), "ActionSpeed", true);
            Add("Attack1", Clip(melee, "Melee_1H_Attack_Slice_Horizontal"), "AttackSpeed", true);
            Add("Attack2", Clip(melee, "Melee_1H_Attack_Slice_Diagonal"), "AttackSpeed", true);
            Add("Attack3", Clip(melee, "Melee_1H_Attack_Chop"), "AttackSpeed", true);
            Add("Hit", Clip(general, "Hit_A"), "ActionSpeed", true);
            Add("Death", Clip(general, "Death_A"), null, false);
            Add("Revive", Clip(special, "Skeletons_Death_Resurrect"), "ActionSpeed", true);

            // State hành động của kỹ năng (T7), dùng chung bảng với CharacterAnimator.PlayAction.
            foreach (var action in MushroomHollow.Gameplay.Animation.CharacterAnimator.ActionStates)
                Add(action.state, AnyClip(action.clip), "ActionSpeed", !action.hold);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            log.AppendLine("Controller: " + ControllerPath);
            return log.ToString();
        }

        /// <summary>Bật loopTime cho các clip trong <see cref="LoopClips"/>. Trả về số file đã import lại.</summary>
        private static int EnsureLoopFlags()
        {
            int changedFiles = 0;
            foreach (string path in Directory.GetFiles(AnimRoot, "*.fbx"))
            {
                string assetPath = path.Replace('\\', '/');
                if (AssetImporter.GetAtPath(assetPath) is not ModelImporter importer) continue;

                ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
                bool changed = false;
                foreach (ModelImporterClipAnimation c in clips)
                {
                    bool shouldLoop = LoopClips.Contains(c.name);
                    if (c.loopTime != shouldLoop) { c.loopTime = shouldLoop; changed = true; }
                }
                if (!changed) continue;
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                changedFiles++;
            }
            return changedFiles;
        }
    }
}
