namespace MushroomHollow.Core
{
    /// <summary>
    /// Ngữ cảnh của một lượt chơi (run), TDD mục 6. Giữ <see cref="RunSeed"/> và chia ra seed con cho từng hệ thống,
    /// để đổi cách rơi vật phẩm không làm bản đồ thay đổi theo. Co-op (T17): chỉ cần đồng bộ RunSeed.
    /// </summary>
    public sealed class RunContext
    {
        private const int FloorSalt = 1;
        private const int SpawnSalt = 2;
        private const int LootSalt = 3;

        public int RunSeed { get; }

        public RunContext(int runSeed) => RunSeed = runSeed;

        /// <summary>Run mới với seed ngẫu nhiên (theo thời gian).</summary>
        public static RunContext CreateRandom() => new(System.Environment.TickCount ^ System.Guid.NewGuid().GetHashCode());

        /// <summary>Bố cục tầng: Hash(runSeed, floor, 1).</summary>
        public int FloorSeed(int floor) => SeedHash.Combine(RunSeed, floor, FloorSalt);

        /// <summary>Quái trong phòng: Hash(runSeed, id phòng, 2). Id phòng gồm cả số tầng để hai tầng không trùng.</summary>
        public int SpawnSeed(int floor, int room) => SeedHash.Combine(RunSeed, RoomKey(floor, room), SpawnSalt);

        /// <summary>Rương, cửa hàng: Hash(runSeed, id phòng, 3).</summary>
        public int LootSeed(int floor, int room) => SeedHash.Combine(RunSeed, RoomKey(floor, room), LootSalt);

        public SeededRandom FloorRandom(int floor) => new(FloorSeed(floor));
        public SeededRandom SpawnRandom(int floor, int room) => new(SpawnSeed(floor, room));
        public SeededRandom LootRandom(int floor, int room) => new(LootSeed(floor, room));

        private static int RoomKey(int floor, int room) => floor * 1000 + room;
    }
}
