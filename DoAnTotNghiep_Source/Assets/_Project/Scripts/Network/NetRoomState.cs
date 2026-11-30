using System.Collections.Generic;
using Fusion;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Player;
using MushroomHollow.Gameplay.Run;
using UnityEngine;

namespace MushroomHollow.Network
{
    /// <summary>
    /// "Ảnh chụp phòng" (T17, Lộ trình 3.5) – Master Client object, một cái cho tầng đang chơi.
    /// Master: gán mỗi con quái một ô, ghi vị trí/hướng/máu/đòn đánh/tinh anh, trạng thái đợt của từng phòng và boss.
    /// Máy khác: sinh quái "con rối" theo ô (cùng loại, cùng tinh anh), nội suy vị trí, diễn lại đòn, chết khi Master báo chết.
    /// Sát thương / hiệu ứng người chơi khác gây ra được gửi tới Master bằng RPC (<see cref="ForwardDamage"/>).
    /// Master thoát: Fusion chuyển quyền object này cho Master mới, máy đó tiếp quản AI (<see cref="TakeOver"/>).
    /// </summary>
    public sealed class NetRoomState : NetworkBehaviour
    {
        public const int Capacity = 48;
        public const int RoomCapacity = 32;
        public const int BossSlot = 255;
        private const float PredictWindow = 0.4f;
        private const float Lerp = 12f;
        private const float SnapDistance = 4f;

        public static NetRoomState Current { get; private set; }

        [Networked] public int FloorKey { get; set; }
        [Networked, Capacity(Capacity)] public NetworkArray<EnemySnap> Enemies => default;
        [Networked, Capacity(RoomCapacity)] public NetworkArray<byte> Rooms => default;
        [Networked] public BossSnap Boss { get; set; }
        /// <summary>Chẩn đoán luật cửa (Master ghi): số lượt đếm, người trong hầm, người đứng, số phiếu, phiếu lâu nhất (×10 s).</summary>
        [Networked] public int RulesTicks { get; set; }
        /// <summary>Run đang chơi (T19: người vào lại giữa run dựng đúng bản đồ, đúng tầng).</summary>
        [Networked] public int RunSeed { get; set; }
        [Networked] public int FloorNo { get; set; }
        /// <summary>Bit i = phòng thứ i của tầng đã có người vào (người vào lại không bị luật cửa chặn ở các phòng này).</summary>
        [Networked] public long VisitedMask { get; set; }
        [Networked] public int VoteInfo { get; set; }

        // Master
        private readonly EnemyBrain[] _brains = new EnemyBrain[Capacity];
        private readonly byte[] _gens = new byte[Capacity];
        private readonly bool[] _attacking = new bool[Capacity];
        private readonly ushort[] _serials = new ushort[Capacity];
        private readonly byte[] _targets = new byte[Capacity];
        private readonly byte[] _killers = new byte[Capacity];
        private readonly Dictionary<EnemyBrain, int> _slotOf = new();
        private byte _bossKiller;
        // Luật cửa (T18): phiếu của từng người và lúc bắt đầu đứng ở cửa đó.
        private readonly Dictionary<int, (int code, float since)> _votes = new();
        private float _moveCooldownUntil;
        private float _nextVoteLog;
        private bool _defeatSent;

        // Máy khác
        private readonly EnemyBrain[] _puppets = new EnemyBrain[Capacity];
        private readonly byte[] _puppetGen = new byte[Capacity];
        private readonly ushort[] _seenSerial = new ushort[Capacity];
        private readonly float[] _predictedAt = new float[Capacity];
        private readonly Dictionary<Health, int> _puppetSlot = new();
        private float _bossPredictedAt;

        // Chung
        private FloorManager _floor;
        private int _boundKey;
        private IBossController _boss;        // boss của tầng (Vua Slime / Nhện Pha Lê / Trái Tim Mốc)
        private IPuppetBoss _puppetBoss;      // phần đồng bộ được của boss đó
        private SlimeKingBoss _king;          // riêng Vua Slime: 3 slime con
        private BossEncounter _encounter;
        private bool _wasAuthority;

        public int ActiveSlots
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Capacity; i++) if (Enemies[i].Kind != 0) n++;
                return n;
            }
        }

        public override void Spawned()
        {
            Current = this;
            _wasAuthority = HasStateAuthority;
            EventBus.Subscribe<HealthDied>(OnHealthDied);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            EventBus.Unsubscribe<HealthDied>(OnHealthDied);
            UnbindFloor();
            ReleaseAllPuppets();
            if (Current == this) Current = null;
        }

        // ================= Gắn với tầng =================

        private bool EnsureFloor()
        {
            FloorManager f = NetScene.Floor;
            int key = NetScene.CurrentKey;
            if (f == null || f.Rooms == null || f.Rooms.Count == 0) { UnbindFloor(); return false; }
            if (f == _floor && key == _boundKey) return true;
            UnbindFloor();
            _floor = f;
            _boundKey = key;
            _boss = null;
            _puppetBoss = null;
            _king = null;
            _encounter = null;
            foreach (RoomInstance room in f.Rooms)
            {
                if (room == null) continue;
                if (room.Spawner != null) room.Spawner.EnemyRegistered += OnEnemyRegistered;
                if (room.Encounter is BossEncounter be && be.Boss != null)
                {
                    _encounter = be;
                    _boss = be.Boss;
                    _puppetBoss = be.Boss.gameObject.GetComponent<IPuppetBoss>();
                    _king = be.Boss.gameObject.GetComponent<SlimeKingBoss>();
                    if (_puppetBoss != null) _puppetBoss.SkillCue += OnBossCue;
                }
            }
            _votes.Clear();
            _defeatSent = false;
            if (HasStateAuthority)
            {
                FloorKey = key;
                for (int i = 0; i < Capacity; i++) { _brains[i] = null; Enemies.Set(i, default); }
                _slotOf.Clear();
                Boss = default;
                _bossKiller = 0;
            }
            else ApplyPuppetMode(f, true);
            return true;
        }

        private void UnbindFloor()
        {
            if (_floor != null && _floor.Rooms != null)
                foreach (RoomInstance room in _floor.Rooms)
                    if (room != null && room.Spawner != null) room.Spawner.EnemyRegistered -= OnEnemyRegistered;
            if (_puppetBoss != null) _puppetBoss.SkillCue -= OnBossCue;
            _floor = null;
            _boundKey = 0;
            _boss = null;
            _puppetBoss = null;
            _king = null;
            _encounter = null;
        }

        /// <summary>Đặt mọi phòng + boss của tầng vào chế độ con rối (máy không phải Master) hoặc trả lại (tiếp quản).</summary>
        public static void ApplyPuppetMode(FloorManager f, bool puppet)
        {
            if (f == null || f.Rooms == null) return;
            foreach (RoomInstance room in f.Rooms)
            {
                if (room == null) continue;
                if (room.Spawner != null) room.Spawner.IsPuppet = puppet;
                if (room.Encounter is BossEncounter be && be.Boss != null && be.Boss.gameObject.TryGetComponent(out IPuppetBoss pb))
                    pb.SetPuppet(puppet);
            }
        }

        // ================= Master =================

        private void OnEnemyRegistered(WaveSpawner spawner, EnemyBrain brain)
        {
            if (!HasStateAuthority || brain == null) return;
            if (_slotOf.TryGetValue(brain, out int old)) Free(old);
            for (int i = 0; i < Capacity; i++)
            {
                if (_brains[i] != null) continue;
                _brains[i] = brain;
                _gens[i] = (byte)(_gens[i] == 255 ? 1 : _gens[i] + 1);
                _attacking[i] = false;
                _killers[i] = 0;
                _targets[i] = 0;
                _slotOf[brain] = i;
                return;
            }
            Debug.LogWarning($"[NetRoomState] Hết ô ({Capacity}) cho quái {brain.name} – máy khác sẽ không thấy con này.");
        }

        private void Free(int i)
        {
            if (_brains[i] != null) _slotOf.Remove(_brains[i]);
            _brains[i] = null;
        }

        private void OnHealthDied(HealthDied e)
        {
            if (!HasStateAuthority || e.Target == null) return;
            byte killer = 0;
            if (e.Killer != null && e.Killer.TryGetComponent(out Health src)) killer = (byte)(NetPlayer.PlayerIdOf(src) + 1);
            if (_boss != null && e.Target == _boss.Health) { _bossKiller = killer; return; }
            if (e.Target.TryGetComponent(out EnemyBrain b) && _slotOf.TryGetValue(b, out int slot)) _killers[slot] = killer;
        }

        private void OnBossCue(byte id, Vector3 point, int seed)
        {
            if (HasStateAuthority && Object != null && Object.IsValid) RPC_BossCue(id, point, seed);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;
            CheckAuthorityChange();
            if (!EnsureFloor()) return;

            // Quái sinh ngoài WaveSpawner (Trái Tim Mốc triệu hồi...): cũng gán ô để máy khác thấy.
            IReadOnlyList<Health> enemies = CombatRegistry.Enemies;
            for (int e = 0; e < enemies.Count; e++)
            {
                Health h = enemies[e];
                if (h != null && !h.IsDead && h.TryGetComponent(out EnemyBrain eb) && !eb.IsPuppet && !_slotOf.ContainsKey(eb) && EnemyKinds.Of(eb) >= 0)
                    OnEnemyRegistered(null, eb);
            }

            for (int i = 0; i < Capacity; i++)
            {
                EnemyBrain b = _brains[i];
                if (b == null || !b.gameObject.activeInHierarchy)
                {
                    if (b != null) Free(i);
                    if (Enemies[i].Kind != 0) Enemies.Set(i, default);
                    continue;
                }
                int kind = EnemyKinds.Of(b);
                if (kind < 0) continue;
                bool attacking = b.Attack != null && b.Attack.IsRunning;
                if (attacking && !_attacking[i])
                {
                    _serials[i]++;
                    _targets[i] = (byte)(NetPlayer.PlayerIdOf(b.Target) + 1);
                }
                _attacking[i] = attacking;
                byte flags = 0;
                if (b.Health.IsDead) flags |= EnemySnap.FlagDead;
                if (b.IsStunned) flags |= EnemySnap.FlagStunned;
                Enemies.Set(i, new EnemySnap
                {
                    Kind = (byte)(kind + 1),
                    Gen = _gens[i],
                    Flags = flags,
                    Elite = b.TryGetComponent(out EliteModifier em) ? (byte)(em.Affix + 1) : (byte)0,
                    Target = _targets[i],
                    Killer = _killers[i],
                    AttackSerial = _serials[i],
                    Hp = b.Health.Current,
                    MaxHp = b.Health.Max,
                    Position = b.transform.position,
                    Yaw = b.transform.eulerAngles.y,
                });
            }

            IReadOnlyList<RoomInstance> rooms = _floor.Rooms;
            if (_floor.Run != null && RunSeed != _floor.Run.RunSeed) RunSeed = _floor.Run.RunSeed;
            if (FloorNo != _floor.Floor) FloorNo = _floor.Floor;
            long visited = 0;
            for (int k = 0; k < rooms.Count && k < 64; k++) if (rooms[k] != null && rooms[k].IsVisited) visited |= 1L << k;
            if (VisitedMask != visited) VisitedMask = visited;
            for (int k = 0; k < RoomCapacity; k++)
            {
                WaveSpawner sp = k < rooms.Count && rooms[k] != null ? rooms[k].Spawner : null;
                byte v = sp != null ? (byte)((int)sp.State | ((sp.WaveIndex + 1) << 2)) : (byte)0;
                if (Rooms[k] != v) Rooms.Set(k, v);
            }

            UpdatePartyRules();

            if (_boss != null && _puppetBoss != null && _boss.IsActive)
            {
                var snap = new BossSnap
                {
                    Active = true,
                    Dead = _boss.Health.IsDead,
                    Merged = _puppetBoss.PhaseFlag,
                    Phase = (byte)_boss.Phase,
                    Killer = _bossKiller,
                    Hp = _boss.Health.Current,
                    MaxHp = _boss.Health.Max,
                    Position = _boss.gameObject.transform.position,
                    Yaw = _boss.gameObject.transform.eulerAngles.y,
                };
                IReadOnlyList<SlimeKingFragment> fr = _king != null ? _king.Fragments : System.Array.Empty<SlimeKingFragment>();
                if (fr.Count > 0) snap.Fragment0 = fr[0].transform.position;
                if (fr.Count > 1) snap.Fragment1 = fr[1].transform.position;
                if (fr.Count > 2) snap.Fragment2 = fr[2].transform.position;
                Boss = snap;
            }
        }

        // ---------- Luật co-op (T18), chỉ Master ----------

        private void UpdatePartyRules()
        {
            if (Runner == null || Runner.GameMode != GameMode.Shared) return;
            float now = Time.time;
            int inDungeon = 0, standing = 0;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Object == null || !p.Object.IsValid || p.SceneKey != FloorKey) { if (p != null) _votes.Remove(p.PlayerId); continue; }
                inDungeon++;
                if (p.LifeState != LifeState.Alive) { _votes.Remove(p.PlayerId); continue; }
                standing++;
                int code = p.Vote;
                if (code == 0) { _votes.Remove(p.PlayerId); continue; }
                if (!_votes.TryGetValue(p.PlayerId, out var v) || v.code != code) _votes[p.PlayerId] = (code, now);
            }
            RulesTicks++;
            float longest = 0f;
            foreach (var kv in _votes) longest = Mathf.Max(longest, now - kv.Value.since);
            VoteInfo = inDungeon * 100000 + standing * 10000 + _votes.Count * 1000 + Mathf.Min(999, Mathf.RoundToInt(longest * 10f));

            // Cả đội không còn ai đứng (tất cả gục / hồn ma) → thua cho cả đội.
            if (inDungeon > 0 && standing == 0)
            {
                if (!_defeatSent) { _defeatSent = true; RPC_TeamDefeated(FloorKey); }
                return;
            }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (_votes.Count > 0 && now >= _nextVoteLog)
            {
                _nextVoteLog = now + 2f;
                var sb = new System.Text.StringBuilder();
                foreach (NetPlayer p in NetPlayer.All)
                    if (p != null && p.Object != null && p.Object.IsValid)
                        sb.Append($" P{p.PlayerId}[key {p.SceneKey} life {p.LifeState} vote {p.Vote}]");
                foreach (var kv in _votes) sb.Append($" vote P{kv.Key}={kv.Value.code} {now - kv.Value.since:0.0}s");
                Debug.Log($"[NetRoomState] Phiếu: tầng {FloorKey}, trong hầm {inDungeon}, đứng {standing},{sb}");
            }
#endif
            if (now < _moveCooldownUntil || _votes.Count == 0) return;

            // Một người đứng ≥ 10 s, hoặc mọi người đang đứng cùng một cửa ≥ 2 s.
            int chosen = 0;
            foreach (var kv in _votes)
                if (now - kv.Value.since >= PartyVote.SoloSeconds) { chosen = kv.Value.code; break; }
            if (chosen == 0 && _votes.Count == standing)
            {
                int code = 0;
                bool same = true, longEnough = true;
                foreach (var kv in _votes)
                {
                    if (code == 0) code = kv.Value.code;
                    else if (kv.Value.code != code) same = false;
                    if (now - kv.Value.since < PartyVote.TeamSeconds) longEnough = false;
                }
                if (same && longEnough) chosen = code;
            }
            if (chosen == 0) return;
            _votes.Clear();
            _moveCooldownUntil = now + 2f;
            RPC_PartyMove(chosen, FloorKey);
        }

        /// <summary>
        /// Kéo cả đội qua cửa / xuống tầng (mọi máy, kể cả Master). <paramref name="floorKey"/>: tầng lệnh áp dụng – gửi kèm vì
        /// Master có thể đã sang tầng mới (FloorKey mạng đổi) trước khi RPC tới máy khác.
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_PartyMove(int code, int floorKey)
        {
            Debug.Log($"[NetRoomState] Lệnh kéo đội {code} (tầng {floorKey}, máy này {NetScene.CurrentKey})");
            if (floorKey != NetScene.CurrentKey) return;
            LastPartyMove = code;
            if (code == PartyVote.Portal)
            {
                EventBus.Publish(new FloorExitRequested());
                return;
            }
            if (PartyVote.TryDecodeDoor(code, out int roomId, out DoorMask dir) && _floor != null && _floor.RoomManager != null)
                _floor.RoomManager.PartyMove(roomId, dir);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_TeamDefeated(int floorKey)
        {
            if (floorKey != NetScene.CurrentKey) return;
            Debug.Log("[NetRoomState] Cả đội không còn ai đứng: thua.");
            RunManager run = RunManager.Instance;
            if (run != null && !run.HasEnded) run.End(victory: false);
        }

        /// <summary>Số cue chiêu boss máy này đã nhận để diễn lại (test).</summary>
        public static int BossCuesReceived { get; private set; }

        /// <summary>Lệnh kéo đội gần nhất (test).</summary>
        public int LastPartyMove { get; private set; }

        // ---------- RPC tới Master ----------

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_DamageEnemy(int slot, byte gen, NetDamage damage, RpcInfo info = default)
        {
            Health target = ResolveTarget(slot, gen);
            if (target == null || target.IsDead) return;
            Health avatar = NetPlayer.AvatarOf(info.Source.PlayerId);
            NetCombat.ApplyFromRemotePlayer(target, damage.ToInfo(avatar != null ? avatar.gameObject : null));
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_StatusEnemy(int slot, byte gen, byte type, float duration, float magnitude, RpcInfo info = default)
        {
            Health target = ResolveTarget(slot, gen);
            if (target == null || target.IsDead || !target.TryGetComponent(out StatusEffectHandler st)) return;
            Health avatar = NetPlayer.AvatarOf(info.Source.PlayerId);
            NetCombat.ApplyStatusFromRemotePlayer(st, (StatusType)type, duration, avatar != null ? avatar.gameObject : null, magnitude);
        }

        private Health ResolveTarget(int slot, byte gen)
        {
            if (slot == BossSlot) return _boss != null ? _boss.Health : null;
            if (slot < 0 || slot >= Capacity) return null;
            EnemyBrain b = _brains[slot];
            return b != null && _gens[slot] == gen ? b.Health : null;
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
        public void RPC_BossCue(byte id, Vector3 point, int seed)
        {
            if (FloorKey != NetScene.CurrentKey || _puppetBoss == null || !_boss.gameObject.activeInHierarchy) return;
            BossCuesReceived++;
            _puppetBoss.PuppetCue(id, point, seed);
        }

        // ================= Máy khác =================

        /// <summary>Gửi sát thương lên quái con rối tới Master. False nếu quái không thuộc ảnh chụp.</summary>
        public bool ForwardDamage(Health target, in DamageInfo info)
        {
            if (!TryGetSlot(target, out int slot, out byte gen)) return false;
            if (slot == BossSlot) _bossPredictedAt = Time.time;
            else _predictedAt[slot] = Time.time;
            RPC_DamageEnemy(slot, gen, NetDamage.From(info));
            return true;
        }

        public void ForwardStatus(Health target, StatusType type, float duration, float magnitude)
        {
            if (TryGetSlot(target, out int slot, out byte gen)) RPC_StatusEnemy(slot, gen, (byte)type, duration, magnitude);
        }

        private bool TryGetSlot(Health target, out int slot, out byte gen)
        {
            gen = 0;
            if (_boss != null && target == _boss.Health) { slot = BossSlot; return true; }
            if (target != null && _puppetSlot.TryGetValue(target, out slot)) { gen = _puppetGen[slot]; return true; }
            slot = -1;
            return false;
        }

        /// <summary>Ô của quái gây đòn (Master), để chủ nhân vật biết ai đánh mình. -1 nếu không rõ.</summary>
        public static int SlotOfSource(GameObject source)
        {
            NetRoomState s = Current;
            if (s == null || source == null) return -1;
            if (s._boss != null && source == s._boss.gameObject) return BossSlot;
            return source.TryGetComponent(out EnemyBrain b) && s._slotOf.TryGetValue(b, out int slot) ? slot : -1;
        }

        /// <summary>Bản con rối của ô trên máy này (nguồn sát thương khi Master báo bị đánh).</summary>
        public static GameObject SourceOfSlot(int slot)
        {
            NetRoomState s = Current;
            if (s == null) return null;
            if (slot == BossSlot) return s._boss != null ? s._boss.gameObject : null;
            if (slot < 0 || slot >= Capacity) return null;
            EnemyBrain p = s._puppets[slot] != null ? s._puppets[slot] : s._brains[slot];
            return p != null ? p.gameObject : null;
        }

        public override void Render()
        {
            if (Object == null || !Object.IsValid) return;
            CheckAuthorityChange();
            if (HasStateAuthority) return;
            if (FloorKey == 0 || FloorKey != NetScene.CurrentKey) { ReleaseAllPuppets(); return; }
            if (!EnsureFloor()) return;
            float dt = Time.deltaTime;

            for (int i = 0; i < Capacity; i++) ApplySlot(i, Enemies[i], dt);

            IReadOnlyList<RoomInstance> rooms = _floor.Rooms;
            long mask = VisitedMask;
            for (int k = 0; k < rooms.Count && k < 64; k++)
                if ((mask & (1L << k)) != 0 && rooms[k] != null && !rooms[k].IsVisited) rooms[k].MarkVisitedQuiet();
            for (int k = 0; k < RoomCapacity && k < rooms.Count; k++)
            {
                WaveSpawner sp = rooms[k] != null ? rooms[k].Spawner : null;
                if (sp == null || !sp.enabled) continue;
                byte v = Rooms[k];
                sp.PuppetSync((RoomCombatState)(v & 3), (v >> 2) - 1);
            }

            ApplyBoss(Boss, dt);
        }

        private void ApplySlot(int i, in EnemySnap s, float dt)
        {
            EnemyBrain p = _puppets[i];
            if (p != null && (!p.gameObject.activeInHierarchy || !p.IsPuppet)) { DropPuppet(i); p = null; }

            if (s.Kind == 0 || (p != null && _puppetGen[i] != s.Gen))
            {
                if (p != null)
                {
                    if (!p.Health.IsDead) PoolService.Release(p.gameObject);
                    DropPuppet(i);
                }
                if (s.Kind == 0) return;
                p = null;
            }

            if (p == null)
            {
                if (s.Dead) return; // vào muộn: không sinh quái đã chết
                GameObject prefab = EnemyKinds.Prefab(s.Kind - 1);
                if (prefab == null) return;
                GameObject go = PoolService.Spawn(prefab, s.Position, Quaternion.Euler(0f, s.Yaw, 0f));
                if (!go.TryGetComponent(out p)) { PoolService.Release(go); return; }
                p.SetPuppet(true);
                if (s.Elite > 0) EliteModifier.Make(p, (EliteAffix)(s.Elite - 1));
                _puppets[i] = p;
                _puppetGen[i] = s.Gen;
                _seenSerial[i] = s.AttackSerial;
                _predictedAt[i] = -10f;
                _puppetSlot[p.Health] = i;
            }

            // Vị trí + hướng (nội suy), tốc chạy cho hoạt ảnh.
            Transform t = p.transform;
            Vector3 before = t.position;
            if ((before - s.Position).sqrMagnitude > SnapDistance * SnapDistance) t.position = s.Position;
            else t.position = Vector3.Lerp(before, s.Position, 1f - Mathf.Exp(-Lerp * dt));
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, s.Yaw, 0f), 1f - Mathf.Exp(-Lerp * dt));
            if (p.Visual != null && dt > 0f)
            {
                Vector3 v = t.position - before;
                v.y = 0f;
                p.Visual.ExternalSpeed01 = Mathf.Clamp01(v.magnitude / dt / 3.5f);
            }

            if (p.Health.IsDead) return;
            if (s.Dead)
            {
                Health killer = s.Killer > 0 ? NetPlayer.AvatarOf(s.Killer - 1) : null;
                p.Health.NetworkKill(killer != null ? killer.gameObject : null);
                return;
            }
            int hp = s.Hp;
            if (Time.time - _predictedAt[i] < PredictWindow) hp = Mathf.Min(hp, p.Health.Current);
            p.Health.SetNetworkHealth(hp, s.MaxHp);
            p.PuppetStunned((s.Flags & EnemySnap.FlagStunned) != 0);
            if (s.AttackSerial != _seenSerial[i])
            {
                _seenSerial[i] = s.AttackSerial;
                p.PuppetAttack(s.Target > 0 ? NetPlayer.AvatarOf(s.Target - 1) : null);
            }
        }

        private void ApplyBoss(in BossSnap s, float dt)
        {
            if (_boss == null || _puppetBoss == null || !s.Active) return;
            if (!_boss.gameObject.activeInHierarchy)
            {
                if (_encounter != null && !_encounter.IsCompleted) _encounter.BeginEncounter(); // Master đã vào trận: bắt đầu theo
                return;
            }
            if (!_puppetBoss.IsPuppet) _puppetBoss.SetPuppet(true);
            Transform t = _boss.gameObject.transform;
            if ((t.position - s.Position).sqrMagnitude > SnapDistance * SnapDistance) t.position = s.Position;
            else t.position = Vector3.Lerp(t.position, s.Position, 1f - Mathf.Exp(-Lerp * dt));
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, s.Yaw, 0f), 1f - Mathf.Exp(-Lerp * dt));

            if (_boss.Health.IsDead) return;
            if (s.Dead)
            {
                Health killer = s.Killer > 0 ? NetPlayer.AvatarOf(s.Killer - 1) : null;
                _boss.Health.NetworkKill(killer != null ? killer.gameObject : null);
                return;
            }
            int hp = s.Hp;
            if (Time.time - _bossPredictedAt < PredictWindow) hp = Mathf.Min(hp, _boss.Health.Current);
            _boss.Health.SetNetworkHealth(hp, s.MaxHp);
            _puppetBoss.PuppetPhase(s.Phase, s.Merged);
            if (_king == null) return;
            IReadOnlyList<SlimeKingFragment> fr = _king.Fragments;
            for (int i = 0; i < fr.Count && i < 3; i++)
            {
                if (fr[i] == null || !fr[i].gameObject.activeSelf) continue;
                Transform ft = fr[i].transform;
                Vector3 target = s.Fragment(i);
                if ((ft.position - target).sqrMagnitude > SnapDistance * SnapDistance) ft.position = target;
                else ft.position = Vector3.Lerp(ft.position, target, 1f - Mathf.Exp(-Lerp * dt));
            }
        }

        private void DropPuppet(int i)
        {
            EnemyBrain p = _puppets[i];
            if (p != null) _puppetSlot.Remove(p.Health);
            _puppets[i] = null;
        }

        private void ReleaseAllPuppets()
        {
            for (int i = 0; i < Capacity; i++)
            {
                EnemyBrain p = _puppets[i];
                if (p != null && p.gameObject.activeInHierarchy && p.IsPuppet && !p.Health.IsDead) PoolService.Release(p.gameObject);
                DropPuppet(i);
            }
            _puppetSlot.Clear();
        }

        // ================= Đổi Master =================

        private void CheckAuthorityChange()
        {
            bool auth = HasStateAuthority;
            if (auth == _wasAuthority) return;
            _wasAuthority = auth;
            if (auth) TakeOver();
        }

        /// <summary>Máy này vừa thành Master: con rối thành quái thật, AI chạy tiếp từ trạng thái hiện tại.</summary>
        private void TakeOver()
        {
            _slotOf.Clear();
            var survivors = new List<EnemyBrain>();
            for (int i = 0; i < Capacity; i++)
            {
                _brains[i] = null;
                _gens[i] = Enemies[i].Gen;
                _serials[i] = Enemies[i].AttackSerial;
                EnemyBrain p = _puppets[i];
                if (p != null && p.gameObject.activeInHierarchy && !p.Health.IsDead) survivors.Add(p);
                _puppets[i] = null;
            }
            _puppetSlot.Clear();
            if (_floor != null) ApplyPuppetMode(_floor, false);
            foreach (EnemyBrain p in survivors)
            {
                p.SetPuppet(false);
                // Đưa lại vào danh sách quái của phòng chứa nó (không thì phòng tưởng đã dọn xong); EnemyRegistered gán ô mới.
                WaveSpawner home = null;
                if (_floor != null)
                    foreach (RoomInstance r in _floor.Rooms)
                        if (r != null && r.Spawner != null && r.Contains(p.transform.position)) { home = r.Spawner; break; }
                if (home != null) home.Register(p);
                else OnEnemyRegistered(null, p);
            }
            Debug.Log("[NetRoomState] Máy này trở thành Master Client: tiếp quản quái của tầng.");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;
    }
}
