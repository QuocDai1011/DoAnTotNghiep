using System;
using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Data;
using MushroomHollow.Gameplay.Boons;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Combat;
using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using MushroomHollow.Gameplay.Enemies.Boss;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Items;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Gameplay.Run
{
    /// <summary>Run kết thúc (thắng hoặc gục ngã): UI hiện màn tổng kết.</summary>
    public readonly struct RunEnded : IEvent
    {
        public readonly RunSummary Summary;
        public readonly string LogPath;
        public RunEnded(in RunSummary summary, string logPath) { Summary = summary; LogPath = logPath; }
    }

    /// <summary>
    /// Điều phối một lượt chơi (run) trong scene Dungeon:
    /// - Đầu run: dùng lớp đã chọn ở làng (T14); vào thẳng scene Dungeon chưa chọn lớp thì hiện bảng chọn lớp.
    /// - Tiến trình vĩnh viễn (T14): túi quả máu mang theo, bộ đếm quái/boss/tầng, nhiệm vụ, cộng Bào Tử vào kho khi kết thúc.
    /// - Đếm số liệu: quái hạ, phòng dọn, sát thương gây/nhận, Hạt Vàng, Bào Tử (boss 30, phòng Tinh anh 10).
    /// - Thắng: qua cổng tầng cuối (bản M2: Tầng 1). Thua: người chơi hết máu (sau khi vật phẩm hồi sinh không cứu được).
    /// - Kết thúc: dừng thời gian, ghi log CSV, phát <see cref="RunEnded"/> cho UI; "Chơi lại" nạp lại scene với seed mới.
    /// Kết thúc run: "Về làng" (GameManager → Hub) hoặc "Chơi lại".
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunManager : MonoBehaviour
    {
        [SerializeField] private FloorManager _floor;
        [SerializeField] private bool _askClassAtStart = true;
        [Tooltip("Dùng lớp đã chọn ở tượng Cây Mẹ trong làng (bỏ qua bảng chọn lớp).")]
        [SerializeField] private bool _useVillageClass = true;
        [SerializeField] private string _villageScene = "Village";
        [SerializeField] private float _deathDelay = 1.6f;
        [SerializeField] private int _bossSpores = 30;
        [SerializeField] private int _eliteSpores = 10;
        [SerializeField, Range(0f, 1f)] private float _sporesKeptOnDefeat = 0.6f;

        private Health _player;
        private float _startTime = -1f;
        private float _deathAt = -1f;
        private int _kills, _rooms, _dealt, _taken, _gold, _spores;
        private string _lastHitBy = "";
        private bool _ended;
        private bool _gateHeld;
        private bool _potionUsed;

        public static RunManager Instance { get; private set; }
        public bool HasEnded => _ended;
        public bool IsChoosingClass { get; private set; }
        public RunSummary LastSummary { get; private set; }
        public float Elapsed => _startTime < 0f ? 0f : Time.unscaledTime - _startTime;

        private void Awake()
        {
            Instance = this;
            if (_floor == null) _floor = GetComponent<FloorManager>();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FloorBuilt>(OnFloorBuilt);
            EventBus.Subscribe<HealthDied>(OnDied);
            EventBus.Subscribe<HealthDamaged>(OnDamaged);
            EventBus.Subscribe<RoomCleared>(OnRoomCleared);
            EventBus.Subscribe<BossDefeated>(OnBossDefeated);
            EventBus.Subscribe<FinalFloorCleared>(OnFinalFloor);
            EventBus.Subscribe<PotionUsed>(OnPotionUsed);
            EventBus.Subscribe<QuestCompleted>(OnQuestCompleted);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FloorBuilt>(OnFloorBuilt);
            EventBus.Unsubscribe<HealthDied>(OnDied);
            EventBus.Unsubscribe<HealthDamaged>(OnDamaged);
            EventBus.Unsubscribe<RoomCleared>(OnRoomCleared);
            EventBus.Unsubscribe<BossDefeated>(OnBossDefeated);
            EventBus.Unsubscribe<FinalFloorCleared>(OnFinalFloor);
            EventBus.Unsubscribe<PotionUsed>(OnPotionUsed);
            EventBus.Unsubscribe<QuestCompleted>(OnQuestCompleted);
            if (Instance == this) Instance = null;
            if (_gateHeld) { InputGate.Pop(); _gateHeld = false; }
        }

        private Health Player
        {
            get
            {
                if (_player == null) _player = CombatRegistry.LocalPlayer;
                return _player;
            }
        }

        // ---------- Bắt đầu run ----------
        private void OnFloorBuilt(FloorBuilt e)
        {
            if (!_ended && e.Manager != null)
            {
                MetaProgress.SetMax("best_floor", e.Manager.Floor);
                MetaProgress.RecordQuest(QuestKind.ReachFloor, "", e.Manager.Floor, absolute: true);
            }
            if (_startTime >= 0f || _ended) return; // phần dưới chỉ chạy ở lần ghép tầng đầu tiên
            if (Player != null && Player.TryGetComponent(out Wallet w)) w.Changed += OnGold;
            if (Player != null && Player.TryGetComponent(out PotionPouch pouch)) pouch.Count = MetaProgress.Level(UpgradeCatalog.StartPotion);
            PlayerClass pc = Player != null ? Player.GetComponent<PlayerClass>() : null;
            if (pc != null && _useVillageClass && TryApplyVillageClass(pc)) _startTime = Time.unscaledTime;
            else if (_askClassAtStart && pc != null) AskClass(pc);
            else _startTime = Time.unscaledTime;
        }

        private static bool TryApplyVillageClass(PlayerClass pc)
        {
            string id = MetaProgress.SelectedClassId;
            if (string.IsNullOrEmpty(id)) return false;
            var cls = GameDatabase.Instance != null ? GameDatabase.Instance.Find<ClassDefinition>(id) : null;
            if (cls == null) return false;
            if (pc.Current != cls) pc.Apply(cls);
            return true;
        }

        private void AskClass(PlayerClass pc)
        {
            ChoiceOption[] options = ClassOptions(out List<ClassDefinition> classes);
            if (options.Length == 0) { _startTime = Time.unscaledTime; return; }
            IsChoosingClass = true;
            EventBus.Publish(new ChoiceRequested(this, "Chọn lớp nhân vật", options, i =>
            {
                pc.Apply(classes[i]);
                MetaProgress.SelectedClassId = classes[i].Id;
                IsChoosingClass = false;
                _startTime = Time.unscaledTime;
            }, cancellable: false));
        }

        /// <summary>Thẻ chọn lớp (Kiếm Sĩ, Cung Thủ, Pháp Sư) dùng chung cho đầu run và tượng Cây Mẹ ở làng.</summary>
        public static ChoiceOption[] ClassOptions(out List<ClassDefinition> classes)
        {
            GameDatabase db = GameDatabase.Instance;
            classes = db != null ? new List<ClassDefinition>(db.Classes) : new List<ClassDefinition>();
            classes.Sort((a, b) => Order(a).CompareTo(Order(b)));
            var options = new ChoiceOption[classes.Count];
            for (int i = 0; i < classes.Count; i++)
            {
                ClassDefinition c = classes[i];
                options[i] = new ChoiceOption(c.DisplayName, $"{c.MaxHealth} máu · {EnergyName(c)}", Describe(c), ClassColor(c));
            }
            return options;
        }

        private static int Order(ClassDefinition c) => c.Id switch { "class.swordsman" => 0, "class.archer" => 1, _ => 2 };

        private static string EnergyName(ClassDefinition c) => c.Energy switch
        {
            Abilities.EnergyType.Rage => "Nộ",
            Abilities.EnergyType.Focus => "Tập Trung",
            _ => "Mana",
        };

        private static string Describe(ClassDefinition c) => c.Id switch
        {
            "class.swordsman" => "Cận chiến, chống chịu. Combo 3 nhát, Khiên Mũ Nấm (giữ chuột phải), Lao Tới, Đại Chấn.",
            "class.archer" => "Bắn xa, sát thương đơn mục tiêu cao. Tên Xuyên (giữ gồng), Nhảy Lùi, Mưa Tên.",
            _ => "Diện rộng, hỗ trợ. Tia Đom Đóm, Cầu Lửa Nấm, Dịch Chuyển, Vòng Sáng Chữa Lành.",
        };

        private static Color ClassColor(ClassDefinition c) => c.Id switch
        {
            "class.swordsman" => new Color(0.95f, 0.55f, 0.3f),
            "class.archer" => new Color(0.45f, 0.85f, 0.4f),
            _ => new Color(0.55f, 0.6f, 1f),
        };

        // ---------- Số liệu ----------
        private void OnGold(Wallet w, int delta)
        {
            if (delta <= 0) return;
            _gold += delta;
            MetaProgress.RecordQuest(QuestKind.CollectGold, "", delta);
        }

        private void OnPotionUsed(PotionUsed e) => _potionUsed = true;

        private void OnQuestCompleted(QuestCompleted e)
        {
            if (Player == null || e.Quest == null) return;
            EventBus.Publish(new FloatingText($"Xong nhiệm vụ: {e.Quest.Text} (+{e.Quest.Reward} Bào Tử)",
                Player.transform.position + Vector3.up * 2.5f, new Color(0.85f, 0.7f, 1f)));
        }

        private void OnDamaged(HealthDamaged e)
        {
            if (_ended || e.Result.Amount <= 0 || e.Target == null) return;
            if (e.Target == Player)
            {
                _taken += e.Result.Amount;
                _lastHitBy = SourceName(e.Info.Source);
            }
            else if (e.Info.Source != null && Player != null && e.Info.Source == Player.gameObject)
            {
                _dealt += e.Result.Amount;
            }
        }

        private void OnDied(HealthDied e)
        {
            if (_ended || e.Target == null) return;
            if (e.Target.Team == Team.Enemy && e.Target.TryGetComponent(out EnemyBrain brain))
            {
                _kills++;
                string id = brain.Definition != null ? brain.Definition.Id : "";
                MetaProgress.Count("kill." + id);   // bộ sưu tập quái (Chú Ốc Sên)
                MetaProgress.Count("kills");
                MetaProgress.RecordQuest(QuestKind.KillEnemy, id, 1);
            }
            // Co-op (T18): chết = Gục, chưa thua; tầng Network báo thua khi cả đội không còn ai đứng.
            if (e.Target == Player && Player.GetComponent<DebugAutoRevive>() == null && !Village.PartySession.Active) _deathAt = Time.unscaledTime + _deathDelay;
        }

        private void OnRoomCleared(RoomCleared e)
        {
            if (_ended) return;
            _rooms++;
            MetaProgress.RecordQuest(QuestKind.ClearRooms, "", 1);
            RoomInstance room = e.Room != null ? e.Room.GetComponentInParent<RoomInstance>() : null;
            if (room != null && room.Node != null && room.Node.Type == RoomType.Elite) _spores += _eliteSpores;
        }

        private void OnBossDefeated(BossDefeated e)
        {
            if (_ended) return;
            _spores += _bossSpores;
            string id = e.Health != null && e.Health.TryGetComponent(out IBossController boss) ? boss.Id : "";
            if (string.IsNullOrEmpty(id)) return;
            MetaProgress.Count("boss." + id);
            MetaProgress.SetFlag("story." + id); // hạ boss lần đầu: mở đoạn hội thoại mới ở làng
            MetaProgress.RecordQuest(QuestKind.DefeatBoss, id, 1);
            if (!_potionUsed) MetaProgress.RecordQuest(QuestKind.BossNoPotion, id, 1);
        }

        private void OnFinalFloor(FinalFloorCleared e)
        {
            Debug.Log($"[RunManager] Qua tầng cuối ({e.Floor}): thắng.");
            End(victory: true);
        }

        private void Update()
        {
            // Chết: chờ hết hoạt ảnh; nếu vật phẩm đã hồi sinh (Trái Tim Thứ Hai) thì không tính.
            if (_deathAt >= 0f && Time.unscaledTime >= _deathAt)
            {
                _deathAt = -1f;
                if (Player != null && Player.IsDead) End(victory: false);
            }
        }

        // ---------- Kết thúc ----------
        public void End(bool victory)
        {
            if (_ended) return;
            _ended = true;
            Health p = Player;
            ClassDefinition cls = p != null && p.TryGetComponent(out PlayerClass pc) ? pc.Current : null;
            var summary = new RunSummary
            {
                Victory = victory,
                ClassId = cls != null ? cls.Id : "-",
                ClassName = cls != null ? cls.DisplayName : "-",
                RunSeed = _floor != null && _floor.Run != null ? _floor.Run.RunSeed : 0,
                FloorReached = _floor != null ? _floor.Floor : 1,
                DurationSeconds = Elapsed,
                Kills = _kills,
                RoomsCleared = _rooms,
                DamageDealt = _dealt,
                DamageTaken = _taken,
                GoldEarned = _gold,
                SporesEarned = _spores,
                SporesKept = victory ? _spores : Mathf.FloorToInt(_spores * _sporesKeptOnDefeat),
                Items = p != null && p.TryGetComponent(out Inventory inv) ? CountItems(inv) : 0,
                Boons = p != null && p.TryGetComponent(out BoonCollection b) ? b.Boons.Count : 0,
                CauseOfDeath = victory ? "" : _lastHitBy,
                EndedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
            };
            // Tiến trình vĩnh viễn: cộng Bào Tử vào kho (nhân Phúc Lành Của Rêu), đếm run, lưu file.
            summary.SporesBanked = MetaProgress.AddSpores(summary.SporesKept);
            MetaProgress.Count("runs");
            if (victory)
            {
                MetaProgress.Count("wins");
                MetaProgress.RecordQuest(QuestKind.WinRun, "", 1);
            }
            MetaProgress.Save();
            summary.SporesTotal = MetaProgress.Spores;
            LastSummary = summary;
            string path = RunLogger.Append(summary);
            Feedback.HitStop.Cancel(); // hit-stop đang chạy sẽ trả timeScale về 1 → hủy trước khi dừng game
            GameManager.Instance?.RequestState(GameState.RunSummary); // lớp phủ (đặt timeScale = 1 nên phải gọi trước)
            Time.timeScale = 0f;
            if (!_gateHeld) { InputGate.Push(); _gateHeld = true; }
            EventBus.Publish(new RunEnded(summary, path));
        }

        private static int CountItems(Inventory inv)
        {
            int n = 0;
            foreach (ItemDefinition it in inv.Items) n += inv.StacksOf(it);
            return n;
        }

        /// <summary>Chơi lại: nạp lại scene (FloorManager tự chọn seed mới nếu Run Seed = 0).</summary>
        public void Restart()
        {
            Time.timeScale = 1f;
            if (_gateHeld) { InputGate.Pop(); _gateHeld = false; }
            HitStopReset();
            PoolService.ClearAll();
            GameManager.Instance?.MarkStateWithoutLoad(GameState.Run); // nạp lại scene run: trạng thái quay về Run
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().buildIndex : 0);
        }

        /// <summary>Về làng: nhận Bào Tử đã cộng, mua nâng cấp, nhận nhiệm vụ.</summary>
        public void ReturnToVillage()
        {
            Time.timeScale = 1f;
            if (_gateHeld) { InputGate.Pop(); _gateHeld = false; }
            HitStopReset();
            PoolService.ClearAll();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.RunSummary && gm.RequestState(GameState.Hub)) return;
            if (Application.CanStreamedLevelBeLoaded(_villageScene)) SceneManager.LoadScene(_villageScene);
            else Debug.LogWarning($"[RunManager] Scene '{_villageScene}' chưa có trong Build Settings.");
        }

        public void Quit()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void HitStopReset() => Feedback.HitStop.Cancel();

        private static string SourceName(GameObject source)
        {
            if (source == null) return "Không rõ";
            if (source.TryGetComponent(out EnemyBrain brain) && brain.Definition != null) return brain.Definition.Id;
            if (source.TryGetComponent(out IBossController boss)) return boss.Id;
            return source.name.Replace("(Clone)", "").Trim();
        }
    }
}
