using System.IO;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Attacks;
using MushroomHollow.Gameplay.Feedback;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace MushroomHollow.Editor.Enemies
{
    /// <summary>
    /// Dựng nội dung quái Tầng 1 cho T4 bằng code (tạo lại được bất cứ lúc nào):
    /// material, hiệu ứng (vòng báo trước, vũng độc, đạn bào tử, bụi bào tử),
    /// EnemyDefinition (chỉ số theo GDD mục 5) và prefab Slime Mốc, Slime nhỏ, Nấm Phun Bào Tử.
    /// Chạy lại sẽ GHI ĐÈ prefab nhưng GIỮ chỉ số đã chỉnh trong EnemyDefinition.
    /// </summary>
    public static class EnemyContentBuilder
    {
        private const string Root = "Assets/_Project/";
        private const string MatDir = Root + "Art/Materials/";
        private const string ModelDir = Root + "Art/Models/Enemies/";
        private const string PrefabDir = Root + "Prefabs/Enemies/";
        private const string FxDir = Root + "Prefabs/FX/";
        private const string DefDir = Root + "Data/Enemies/";

        [MenuItem("Mushroom Hollow/Enemies/Build Floor 1 Enemies")]
        public static void BuildMenu() => Debug.Log("[EnemyContentBuilder]\n" + Build());

        public static string Build()
        {
            foreach (string d in new[] { MatDir, PrefabDir, FxDir, DefDir }) Directory.CreateDirectory(d);
            var log = new System.Text.StringBuilder();

            // ---------- Material ----------
            Material telegraph = UnlitTransparent("M_FX_Telegraph", new Color(1f, 0.25f, 0.15f, 1f));
            Material puddle = UnlitTransparent("M_FX_PoisonPuddle", new Color(0.55f, 0.95f, 0.2f, 1f));
            Material orb = LitEmissive("M_FX_SporeOrb", new Color(0.6f, 1f, 0.25f), new Color(0.9f, 2.2f, 0.4f));
            Material sporeParticle = ParticleMaterial("M_FX_SporeParticle");

            // ---------- Hiệu ứng ----------
            GameObject telegraphPrefab = BuildTelegraph(telegraph);
            GameObject sporeBurst = BuildSporeBurst(sporeParticle);
            DamageZone puddlePrefab = BuildPuddle(puddle);
            EnemyProjectile orbPrefab = BuildOrb(orb, puddlePrefab);
            log.AppendLine("FX: telegraph, spore burst, poison puddle, spore orb");

            // ---------- Định nghĩa ----------
            EnemyDefinition slimeSmall = Definition("ENM_SlimeMold_Small", "enemy.slime_mold_small", d =>
            {
                Set(d, "_role", (int)EnemyRole.Rusher); Set(d, "_budgetCost", 0); Set(d, "_maxHealth", 12);
                Set(d, "_damage", 5f); Set(d, "_moveSpeed", 3.8f); Set(d, "_detectionRadius", 12f);
                Set(d, "_attackRange", 2.8f); Set(d, "_attackCooldown", 0.9f); Set(d, "_goldDrop", new Vector2Int(0, 1));
            });
            EnemyDefinition slime = Definition("ENM_SlimeMold", "enemy.slime_mold", d =>
            {
                Set(d, "_role", (int)EnemyRole.Rusher); Set(d, "_budgetCost", 2); Set(d, "_maxHealth", 30);
                Set(d, "_damage", 8f); Set(d, "_moveSpeed", 3.2f); Set(d, "_detectionRadius", 10f);
                Set(d, "_attackRange", 3.5f); Set(d, "_attackCooldown", 1.1f); Set(d, "_goldDrop", new Vector2Int(1, 3));
            });
            EnemyDefinition spore = Definition("ENM_SporeShooter", "enemy.spore_shooter", d =>
            {
                Set(d, "_role", (int)EnemyRole.Ranged); Set(d, "_budgetCost", 3); Set(d, "_maxHealth", 40);
                Set(d, "_damage", 10f); Set(d, "_moveSpeed", 2.6f); Set(d, "_detectionRadius", 12f);
                Set(d, "_attackRange", 9f); Set(d, "_preferredRange", 7f); Set(d, "_attackCooldown", 1.8f);
                Set(d, "_knockbackResistance", 0.2f); Set(d, "_goldDrop", new Vector2Int(2, 5));
            });

            // ---------- Prefab quái ----------
            GameObject smallPrefab = BuildSlime("PF_Enemy_SlimeMold_Small", slimeSmall, 0.6f, telegraphPrefab, sporeBurst, null);
            GameObject slimePrefab = BuildSlime("PF_Enemy_SlimeMold", slime, 1f, telegraphPrefab, sporeBurst, smallPrefab.GetComponent<EnemyBrain>());
            GameObject sporePrefab = BuildSporeShooter("PF_Enemy_SporeShooter", spore, orbPrefab, sporeBurst);

            SetPrefab(slimeSmall, smallPrefab);
            SetPrefab(slime, slimePrefab);
            SetPrefab(spore, sporePrefab);
            AssetDatabase.SaveAssets();
            log.AppendLine("Enemies: " + slimePrefab.name + ", " + smallPrefab.name + ", " + sporePrefab.name);
            return log.ToString();
        }

        // ================= Quái =================

        private static GameObject BuildSlime(string name, EnemyDefinition def, float scale, GameObject telegraph, GameObject burst, EnemyBrain child)
        {
            GameObject root = EnemyRoot(name, def, radius: 0.45f * scale, height: 0.8f * scale, burst);
            Transform visual = Visual(root, ModelDir + "SM_SlimeMold.fbx", scale);
            var ev = root.AddComponent<EnemyVisual>();
            Set(ev, "_root", visual);
            Set(ev, "_hopHeight", 0.18f * scale);
            Set(ev, "_hopFrequency", 3.2f);
            Set(ev, "_telegraphScale", new Vector3(0.28f, -0.35f, 0.28f));

            Hurtbox(root, new Vector3(0f, 0.4f * scale, 0f), 0.5f * scale);

            var hitGo = new GameObject("AttackHitbox") { layer = PhysicsLayers.EnemyHitbox };
            hitGo.transform.SetParent(root.transform, false);
            var hitbox = hitGo.AddComponent<Hitbox>();
            Set(hitbox, "_localCenter", new Vector3(0f, 0.4f * scale, 0f));
            Set(hitbox, "_radius", 0.9f * Mathf.Max(0.75f, scale));
            Set(hitbox, "_arcAngle", 360f);
            Set(hitbox, "_targetLayers", (LayerMask)PhysicsLayers.PlayerHurtboxMask);

            var leap = root.AddComponent<SlimeLeapAttack>();
            Set(leap, "_hitbox", hitbox);
            Set(leap, "_telegraphPrefab", telegraph);
            Set(leap, "_hitRadius", 0.9f * Mathf.Max(0.75f, scale));
            Set(leap, "_leapHeight", 1.1f * Mathf.Max(0.7f, scale));
            Set(leap, "_maxLeapDistance", 4.5f * Mathf.Max(0.8f, scale));
            if (scale < 1f) { Set(leap, "_windup", 0.4f); Set(leap, "_leapDuration", 0.35f); }

            if (child != null)
            {
                var split = root.AddComponent<SlimeSplit>();
                Set(split, "_childPrefab", child);
            }
            return Save(root, PrefabDir + name + ".prefab");
        }

        private static GameObject BuildSporeShooter(string name, EnemyDefinition def, EnemyProjectile orb, GameObject burst)
        {
            GameObject root = EnemyRoot(name, def, radius: 0.45f, height: 1.2f, burst);
            Transform visual = Visual(root, ModelDir + "SM_SporeShooter.fbx", 1f);
            var ev = root.AddComponent<EnemyVisual>();
            Set(ev, "_root", visual);
            Set(ev, "_hopHeight", 0.03f);
            Set(ev, "_hopFrequency", 2.4f);
            Set(ev, "_telegraphScale", new Vector3(0.18f, 0.12f, 0.18f));

            Hurtbox(root, new Vector3(0f, 0.6f, 0f), 0.55f);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0f, 0.35f, 0.5f);

            var volley = root.AddComponent<SporeVolleyAttack>();
            Set(volley, "_projectilePrefab", orb);
            Set(volley, "_muzzle", muzzle);
            return Save(root, PrefabDir + name + ".prefab");
        }

        internal static GameObject EnemyRoot(string name, EnemyDefinition def, float radius, float height, GameObject burst)
        {
            var root = new GameObject(name) { layer = PhysicsLayers.Enemy };
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = height;
            agent.speed = def.MoveSpeed;
            agent.angularSpeed = 720f;
            agent.acceleration = 24f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.enabled = false; // EnemyBrain.Restart bật khi quái đã ở đúng chỗ xuất hiện

            var health = root.AddComponent<Health>();
            Set(health, "_team", (int)Team.Enemy);
            Set(health, "_maxHealth", def.MaxHealth);
            root.AddComponent<Knockback>();
            root.AddComponent<Perception>();
            var brain = root.AddComponent<EnemyBrain>();
            Set(brain, "_definition", def);
            Set(brain, "_spawnVfx", burst);
            Set(brain, "_deathVfx", burst);
            root.AddComponent<HitFlash>();
            return root;
        }

        internal static Transform Visual(GameObject root, string modelPath, float scale)
        {
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localScale = Vector3.one * scale;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) throw new System.Exception("Không tìm thấy model " + modelPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = "Model";
            inst.transform.SetParent(visual, false);
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return visual;
        }

        internal static void Hurtbox(GameObject root, Vector3 center, float radius)
        {
            var go = new GameObject("Hurtbox") { layer = PhysicsLayers.EnemyHurtbox };
            go.transform.SetParent(root.transform, false);
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = center;
            col.radius = radius;
            go.AddComponent<Hurtbox>();
        }

        // ================= Hiệu ứng =================

        private static GameObject BuildTelegraph(Material mat)
        {
            var root = new GameObject("PF_FX_Telegraph_Circle");
            var t = root.AddComponent<GroundTelegraph>();
            GroundDisc area = Disc(root.transform, "Area", mat, new Color(1f, 0.25f, 0.15f, 0.22f));
            GroundDisc fill = Disc(root.transform, "Fill", mat, new Color(1f, 0.25f, 0.15f, 0.45f));
            Set(t, "_area", area);
            Set(t, "_fill", fill);
            return Save(root, FxDir + root.name + ".prefab");
        }

        private static DamageZone BuildPuddle(Material mat)
        {
            var root = new GameObject("PF_Hazard_PoisonPuddle");
            var zone = root.AddComponent<DamageZone>();
            GroundDisc disc = Disc(root.transform, "Disc", mat, new Color(0.55f, 0.95f, 0.2f, 0.5f));
            disc.transform.localPosition = Vector3.up * 0.02f;
            Set(zone, "_disc", disc);
            Set(zone, "_radius", 1.1f);
            Set(zone, "_lifetime", 3f);
            Set(zone, "_tickInterval", 0.5f);
            Set(zone, "_tickDamage", 2f);
            return Save(root, FxDir + root.name + ".prefab").GetComponent<DamageZone>();
        }

        private static EnemyProjectile BuildOrb(Material mat, DamageZone puddle)
        {
            var root = new GameObject("PF_Projectile_SporeOrb");
            var p = root.AddComponent<EnemyProjectile>();
            Set(p, "_radius", 0.25f);
            Set(p, "_impactZonePrefab", puddle);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.name = "Ball";
            ball.transform.SetParent(root.transform, false);
            ball.transform.localScale = Vector3.one * 0.4f;
            ball.GetComponent<MeshRenderer>().sharedMaterial = mat;
            ball.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.type = LightType.Point;
            light.color = new Color(0.6f, 1f, 0.3f);
            light.range = 2.5f;
            light.intensity = 2f;
            light.shadows = LightShadows.None;
            return Save(root, FxDir + root.name + ".prefab").GetComponent<EnemyProjectile>();
        }

        private static GameObject BuildSporeBurst(Material mat)
        {
            var root = new GameObject("PF_FX_SporeBurst");
            var vfx = root.AddComponent<PooledVfx>();
            Set(vfx, "_lifetime", 1.4f);
            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.95f, 0.55f, 0.9f), new Color(0.6f, 0.85f, 0.35f, 0.8f));
            main.gravityModifier = -0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28), new ParticleSystem.Burst(0.25f, 12) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
            var r = root.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return Save(root, FxDir + root.name + ".prefab");
        }

        private static GroundDisc Disc(Transform parent, string name, Material mat, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = GroundDisc.SharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var disc = go.AddComponent<GroundDisc>();
            Set(disc, "_color", color);
            return disc;
        }

        // ================= Material =================

        internal static Material UnlitTransparent(string name, Color color)
        {
            Material m = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Material LitEmissive(string name, Color baseColor, Color emission)
        {
            Material m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material ParticleMaterial(string name)
        {
            Material m = LoadOrCreate(name, "Universal Render Pipeline/Particles/Unlit");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            Texture2D tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material LoadOrCreate(string name, string shaderName)
        {
            string path = MatDir + name + ".mat";
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception("Không tìm thấy shader " + shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            return m;
        }

        // ================= Tiện ích =================

        private static EnemyDefinition Definition(string file, string id, System.Action<EnemyDefinition> initialize)
        {
            string path = DefDir + file + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (def != null) return def; // giữ chỉ số đã chỉnh tay
            def = ScriptableObject.CreateInstance<EnemyDefinition>();
            Set(def, "_id", id);
            Set(def, "_nameKey", id);
            initialize(def);
            AssetDatabase.CreateAsset(def, path);
            return def;
        }

        private static void SetPrefab(EnemyDefinition def, GameObject prefab)
        {
            Set(def, "_prefab", prefab);
            EditorUtility.SetDirty(def);
        }

        internal static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Gán field private [SerializeField] qua SerializedObject (đúng cách Inspector lưu).</summary>
        internal static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) throw new System.Exception($"{target.GetType().Name} không có field {field}");
            switch (value)
            {
                case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Vector3 v: p.vector3Value = v; break;
                case Vector2Int v: p.vector2IntValue = v; break;
                case Color c: p.colorValue = c; break;
                case LayerMask m: p.intValue = m.value; break;
                case Object o: p.objectReferenceValue = o; break;
                case null: p.objectReferenceValue = null; break;
                default: throw new System.Exception($"Kiểu {value.GetType().Name} chưa hỗ trợ");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
