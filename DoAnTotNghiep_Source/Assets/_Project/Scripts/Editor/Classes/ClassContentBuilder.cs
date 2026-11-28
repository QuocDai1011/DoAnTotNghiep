using System.IO;
using MushroomHollow.Editor.Animation;
using MushroomHollow.Gameplay.Abilities;
using MushroomHollow.Gameplay.Abilities.Archer;
using MushroomHollow.Gameplay.Abilities.Mage;
using MushroomHollow.Gameplay.Abilities.Swordsman;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Feedback;
using MushroomHollow.Gameplay.Player;
using UnityEditor;
using UnityEngine;

namespace MushroomHollow.Editor.Classes
{
    /// <summary>
    /// Dựng nội dung T7 bằng code (tạo lại được): Animator Controller có state kỹ năng, đạn/vùng hiệu ứng,
    /// 9 AbilityDefinition, 3 ClassDefinition (chỉ số GDD mục 4), model 3 lớp (KayKit Knight/Ranger/Mage + vũ khí),
    /// và gắn AbilitySystem vào PF_Player_Base. Chạy lại ghi đè cấu hình kỹ năng/lớp về giá trị GDD.
    /// </summary>
    public static class ClassContentBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string AbilityDir = Root + "Data/Abilities/";
        private const string ClassDir = Root + "Data/Classes/";
        private const string ModelDir = Root + "Prefabs/Player/Models/";
        private const string FxDir = Root + "Prefabs/FX/";
        private const string MatDir = Root + "Art/Materials/";
        private const string PlayerPrefab = Root + "Prefabs/Player/PF_Player_Base.prefab";
        private const string AdvDir = "Assets/ThirdParty/KayKit/KayKit_Adventurers_2.0_FREE/";

        [MenuItem("Mushroom Hollow/Classes/Build Classes + Abilities")]
        public static void BuildMenu() => Debug.Log("[ClassContentBuilder]\n" + Build());

        public static string Build()
        {
            foreach (string d in new[] { AbilityDir, ClassDir, ModelDir, FxDir }) Directory.CreateDirectory(d);
            var log = new System.Text.StringBuilder();
            log.Append(CharacterAnimatorBuilder.Build());

            // ---------- FX ----------
            GameObject burst = AssetDatabase.LoadAssetAtPath<GameObject>(FxDir + "PF_FX_SporeBurst.prefab");
            EffectZone zone = BuildZone();
            Projectile arrow = BuildArrow();
            Projectile fireball = BuildFireball();

            // ---------- Kỹ năng ----------
            var shield = Ability<MushroomShieldAbility>("ABL_MushroomShield", "ability.mushroom_shield", AbilitySlot.Secondary, 6f, 0f, after: true, name: "Khiên Mũ Nấm");
            var lunge = Ability<LungeAbility>("ABL_Lunge", "ability.lunge", AbilitySlot.Dash, 3f, 0f, dash: true, name: "Lao Tới");
            var slam = Ability<GroundSlamAbility>("ABL_GroundSlam", "ability.ground_slam", AbilitySlot.Special, 0f, 100f, name: "Đại Chấn");
            Set(slam, "_impactVfx", burst); Set(slam, "_shockwaveZone", zone);

            var pierce = Ability<PiercingShotAbility>("ABL_PiercingShot", "ability.piercing_shot", AbilitySlot.Secondary, 4f, 0f, after: true, name: "Tên Xuyên");
            Set(pierce, "_arrowPrefab", arrow);
            var backJump = Ability<BackJumpAbility>("ABL_BackJump", "ability.back_jump", AbilitySlot.Dash, 4f, 0f, dash: true, name: "Nhảy Lùi");
            Set(backJump, "_trapPrefab", zone);
            var rain = Ability<ArrowRainAbility>("ABL_ArrowRain", "ability.arrow_rain", AbilitySlot.Special, 0f, 100f, name: "Mưa Tên");
            Set(rain, "_zonePrefab", zone);

            var fire = Ability<FireballAbility>("ABL_Fireball", "ability.fireball", AbilitySlot.Secondary, 0f, 25f, name: "Cầu Lửa Nấm");
            Set(fire, "_fireballPrefab", fireball); Set(fire, "_explosionVfx", burst); Set(fire, "_flashZone", zone);
            var blink = Ability<BlinkAbility>("ABL_Blink", "ability.blink", AbilitySlot.Dash, 4f, 0f, dash: true, name: "Dịch Chuyển");
            Set(blink, "_slowZonePrefab", zone); Set(blink, "_vfx", burst);
            var aura = Ability<HealingAuraAbility>("ABL_HealingAura", "ability.healing_aura", AbilitySlot.Special, 20f, 100f, name: "Vòng Sáng Chữa Lành");
            Set(aura, "_zonePrefab", zone);
            log.AppendLine("9 kỹ năng → " + AbilityDir);

            // ---------- Model ----------
            GameObject knight = ExtractKnightModel();
            GameObject ranger = BuildModel("PF_ClassModel_Ranger", AdvDir + "Characters/fbx/Ranger.fbx",
                (AdvDir + "Assets/fbx(unity)/bow_withString.fbx", "handslot.l"));
            GameObject mage = BuildModel("PF_ClassModel_Mage", AdvDir + "Characters/fbx/Mage.fbx",
                (AdvDir + "Assets/fbx(unity)/staff.fbx", "handslot.r"));

            // ---------- Lớp (GDD mục 4) ----------
            var sw = Class("CLS_Swordsman", "class.swordsman", "Kiếm Sĩ Nấm", 140, 0.15f, 5f, 18f, 1.6f, 0.05f, 1.5f,
                EnergyType.Rage, PrimaryAttackKind.SwordCombo, shield, lunge, slam, ClassPassive.RootedBody, knight);
            var ar = Class("CLS_Archer", "class.archer", "Cung Thủ Lá", 95, 0.05f, 6f, 12f, 2.5f, 0.10f, 2f,
                EnergyType.Focus, PrimaryAttackKind.Bow, pierce, backJump, rain, ClassPassive.HawkEye, ranger);
            var mg = Class("CLS_Mage", "class.mage", "Pháp Sư Đom Đóm", 85, 0f, 5.5f, 10f, 2f, 0.05f, 1.5f,
                EnergyType.Mana, PrimaryAttackKind.FireflyBeam, fire, blink, aura, ClassPassive.Glimmer, mage);
            log.AppendLine("3 lớp → " + ClassDir);

            UpdatePlayerPrefab(sw, new[] { sw, ar, mg }, arrow, burst);
            log.AppendLine("Đã cập nhật " + PlayerPrefab);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // ================= Prefab người chơi =================

        private static void UpdatePlayerPrefab(ClassDefinition defaultClass, ClassDefinition[] debug, Projectile arrow, GameObject burst)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                var oldDash = root.GetComponent<DashAbility>();
                if (oldDash != null) Object.DestroyImmediate(oldDash, true);

                Ensure<StatusEffectHandler>(root);
                Ensure<PlayerEnergy>(root);
                Ensure<AbilityRunner>(root);
                var bow = Ensure<BowShooter>(root);
                Set(bow, "_arrowPrefab", arrow);
                bow.enabled = false;
                var beam = Ensure<FireflyBeam>(root);
                Set(beam, "_line", EnsureBeamLine(root));
                beam.enabled = false;
                Ensure<RootedBodyPassive>(root);
                var shield = Ensure<MushroomShield>(root);
                Set(shield, "_parryVfx", burst);
                var pc = Ensure<PlayerClass>(root);
                Set(pc, "_class", defaultClass);
                SetArray(pc, "_debugClasses", debug);
                Set(pc, "_visualRoot", root.transform.Find("Visual"));
                Ensure<AbilityDebugHud>(root);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static LineRenderer EnsureBeamLine(GameObject root)
        {
            Transform t = root.transform.Find("FireflyBeamLine");
            if (t == null)
            {
                t = new GameObject("FireflyBeamLine").transform;
                t.SetParent(root.transform, false);
            }
            var lr = t.GetComponent<LineRenderer>();
            if (lr == null) lr = t.gameObject.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.14f;
            lr.numCapVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_SlashTrail.mat");
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.55f), 0f), new GradientColorKey(new Color(0.6f, 1f, 0.5f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 1f) });
            lr.colorGradient = g;
            lr.enabled = false;
            return lr;
        }

        // ================= Model =================

        private static GameObject ExtractKnightModel()
        {
            string path = ModelDir + "PF_ClassModel_Knight.prefab";
            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                Transform model = player.transform.Find("Visual/Model");
                if (model == null)
                {
                    var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (existing != null) return existing; // đã tách từ lần chạy trước
                    throw new System.Exception("PF_Player_Base không có Visual/Model");
                }
                GameObject copy = Object.Instantiate(model.gameObject);
                copy.name = "PF_ClassModel_Knight";
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localScale = model.localScale;
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(copy, path);
                Object.DestroyImmediate(copy);
                return prefab;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
        }

        private static GameObject BuildModel(string name, string fbx, params (string asset, string bone)[] attachments)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx) ?? throw new System.Exception("Thiếu " + fbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = name;
            go.transform.localScale = Vector3.one * 0.8f;
            var animator = go.GetComponentInChildren<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            animator.applyRootMotion = false;
            foreach (var (a, bone) in attachments)
            {
                Transform slot = FindDeep(go.transform, bone) ?? FindDeep(go.transform, "handslot.r");
                var weapon = AssetDatabase.LoadAssetAtPath<GameObject>(a);
                if (slot == null || weapon == null) { Debug.LogWarning($"Không gắn được {a} vào {bone}"); continue; }
                var w = (GameObject)PrefabUtility.InstantiatePrefab(weapon);
                w.transform.SetParent(slot, false);
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, ModelDir + name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        // ================= FX =================

        private static EffectZone BuildZone()
        {
            var root = new GameObject("PF_FX_EffectZone");
            var zone = root.AddComponent<EffectZone>();
            var discGo = new GameObject("Disc");
            discGo.transform.SetParent(root.transform, false);
            discGo.transform.localPosition = Vector3.up * 0.04f;
            discGo.AddComponent<MeshFilter>().sharedMesh = GroundDisc.SharedMesh;
            discGo.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_FX_PoisonPuddle.mat");
            var disc = discGo.AddComponent<GroundDisc>();
            Set(zone, "_disc", disc);
            return Save(root, FxDir + root.name + ".prefab").GetComponent<EffectZone>();
        }

        private static Projectile BuildArrow()
        {
            var root = new GameObject("PF_Projectile_Arrow");
            root.AddComponent<Projectile>();
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(shaft.GetComponent<Collider>());
            shaft.name = "Shaft";
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localScale = new Vector3(0.06f, 0.06f, 0.8f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = Lit("M_FX_Arrow", new Color(0.55f, 0.4f, 0.22f), new Color(0.2f, 0.15f, 0.05f));
            var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(tip.GetComponent<Collider>());
            tip.name = "Tip";
            tip.transform.SetParent(root.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0f, 0.42f);
            tip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            tip.transform.localScale = new Vector3(0.12f, 0.06f, 0.12f);
            tip.GetComponent<MeshRenderer>().sharedMaterial = Lit("M_FX_ArrowTip", new Color(0.6f, 0.9f, 0.4f), new Color(0.3f, 0.7f, 0.2f));
            var trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.widthMultiplier = 0.08f;
            trail.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_SlashTrail.mat");
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return Save(root, FxDir + root.name + ".prefab").GetComponent<Projectile>();
        }

        private static Projectile BuildFireball()
        {
            var root = new GameObject("PF_Projectile_Fireball");
            root.AddComponent<Projectile>();
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.name = "Ball";
            ball.transform.SetParent(root.transform, false);
            ball.transform.localScale = Vector3.one * 0.55f;
            ball.GetComponent<MeshRenderer>().sharedMaterial = Lit("M_FX_Fireball", new Color(1f, 0.5f, 0.15f), new Color(3f, 1.2f, 0.2f));
            ball.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.range = 3f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;
            return Save(root, FxDir + root.name + ".prefab").GetComponent<Projectile>();
        }

        // ================= Dữ liệu =================

        private static T Ability<T>(string file, string id, AbilitySlot slot, float cooldown, float cost, bool dash = false, bool after = false, string name = null)
            where T : AbilityDefinition
        {
            string path = AbilityDir + file + ".asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(a, path);
            }
            Set(a, "_id", id);
            Set(a, "_nameKey", id);
            Set(a, "_displayName", name ?? file.Replace("ABL_", ""));
            Set(a, "_slot", (int)slot);
            Set(a, "_cooldown", cooldown);
            Set(a, "_charges", 1);
            Set(a, "_energyCost", cost);
            Set(a, "_cooldownAfterEnd", after);
            Set(a, "_blocksPrimary", true);
            Set(a, "_isDash", dash);
            Set(a, "_invulnerableTime", 0.2f);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static ClassDefinition Class(string file, string id, string display, int hp, float armor, float speed, float damage,
            float aps, float crit, float critMult, EnergyType energy, PrimaryAttackKind primary,
            AbilityDefinition secondary, AbilityDefinition dash, AbilityDefinition special, ClassPassive passive, GameObject model)
        {
            string path = ClassDir + file + ".asset";
            var c = AssetDatabase.LoadAssetAtPath<ClassDefinition>(path);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<ClassDefinition>();
                AssetDatabase.CreateAsset(c, path);
            }
            Set(c, "_id", id); Set(c, "_nameKey", id); Set(c, "_displayName", display);
            Set(c, "_maxHealth", hp); Set(c, "_armor", armor); Set(c, "_moveSpeed", speed); Set(c, "_baseDamage", damage);
            Set(c, "_attacksPerSecond", aps); Set(c, "_critChance", crit); Set(c, "_critMultiplier", critMult);
            Set(c, "_energy", (int)energy); Set(c, "_maxEnergy", 100f);
            Set(c, "_primary", (int)primary); Set(c, "_secondary", secondary); Set(c, "_dash", dash); Set(c, "_special", special);
            Set(c, "_passive", (int)passive); Set(c, "_modelPrefab", model);
            EditorUtility.SetDirty(c);
            return c;
        }

        // ================= Tiện ích =================

        private static Material Lit(string name, Color color, Color emission)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field) ?? throw new System.Exception($"{target.GetType().Name} không có {field}");
            switch (value)
            {
                case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueFlag = i; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Object o: p.objectReferenceValue = o; break;
                default: throw new System.Exception("Kiểu chưa hỗ trợ: " + value?.GetType());
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
