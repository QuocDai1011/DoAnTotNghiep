using MushroomHollow.Gameplay.Dungeon;
using MushroomHollow.Gameplay.Enemies;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    /// <summary>T18 – mã phiếu luật cửa và hệ số độ khó theo số người.</summary>
    public class PartyVoteTests
    {
        [TestCase(0, DoorMask.North)]
        [TestCase(7, DoorMask.East)]
        [TestCase(11, DoorMask.South)]
        [TestCase(31, DoorMask.West)]
        public void DoorCode_RoundTrips(int room, DoorMask dir)
        {
            int code = PartyVote.DoorCode(room, dir);
            Assert.Greater(code, 0);
            Assert.IsTrue(PartyVote.TryDecodeDoor(code, out int r, out DoorMask d));
            Assert.AreEqual(room, r);
            Assert.AreEqual(dir, d);
        }

        [Test]
        public void PortalAndNone_AreNotDoors()
        {
            Assert.IsFalse(PartyVote.TryDecodeDoor(PartyVote.Portal, out _, out _));
            Assert.IsFalse(PartyVote.TryDecodeDoor(0, out _, out _));
        }

        [TestCase(1, 1f)]
        [TestCase(2, 1.7f)]
        [TestCase(3, 2.3f)]
        [TestCase(4, 2.9f)]
        public void PartyHealthFactor_MatchesRoadmap(int players, float factor) =>
            Assert.AreEqual(factor, EnemyScaling.PartyHealthFactor(players), 1e-4f);
    }
}
