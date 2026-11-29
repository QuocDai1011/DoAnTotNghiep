using System.Collections.Generic;
using MushroomHollow.Core;
using MushroomHollow.Gameplay.Classes;
using MushroomHollow.Gameplay.Interaction;
using MushroomHollow.Gameplay.Meta;
using MushroomHollow.Gameplay.Run;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomHollow.Gameplay.Village
{
    /// <summary>Đặt trên scene Village: áp lớp đã chọn cho nhân vật khi vào làng, bảo đảm có đủ 3 nhiệm vụ.</summary>
    public sealed class VillageDirector : MonoBehaviour
    {
        [SerializeField] private PlayerClass _player;

        private void Start()
        {
            QuestCatalog.EnsureActive(MetaProgress.Data);
            string id = MetaProgress.SelectedClassId;
            if (_player == null || string.IsNullOrEmpty(id) || GameDatabase.Instance == null) return;
            ClassDefinition c = GameDatabase.Instance.Find<ClassDefinition>(id);
            if (c != null && _player.Current != c) _player.Apply(c);
        }
    }
}
