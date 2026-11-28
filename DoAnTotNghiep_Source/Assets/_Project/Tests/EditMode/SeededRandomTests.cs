using System.Collections.Generic;
using System.Linq;
using MushroomHollow.Core;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    public class SeededRandomTests
    {
        [Test]
        public void SameSeed_ProducesSameSequence()
        {
            var a = new SeededRandom(2026);
            var b = new SeededRandom(2026);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(a.NextUInt(), b.NextUInt());
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentSequences()
        {
            var a = new SeededRandom(1);
            var b = new SeededRandom(2);
            int same = 0;
            for (int i = 0; i < 100; i++) if (a.NextUInt() == b.NextUInt()) same++;
            Assert.Less(same, 3);
        }

        // Giá trị chuẩn tính độc lập (script Python cài lại xoshiro128** + SplitMix32).
        // Test này đỏ nghĩa là thuật toán bị đổi → mọi seed cũ (bản đồ, test 1.000 seed) sẽ khác.
        [Test]
        public void GoldenValues_AreStable()
        {
            var r = new SeededRandom(12345);
            Assert.AreEqual(518667457u, r.NextUInt());
            Assert.AreEqual(440444462u, r.NextUInt());
            Assert.AreEqual(4232892992u, r.NextUInt());

            var n = new SeededRandom(-7);
            Assert.AreEqual(4105674630u, n.NextUInt());
            Assert.AreEqual(1549025917u, n.NextUInt());
        }

        [Test]
        public void RangeInt_StaysWithinBounds_AndHitsBothEnds()
        {
            var r = new SeededRandom(7);
            bool sawMin = false, sawMax = false;
            for (int i = 0; i < 10000; i++)
            {
                int v = r.Range(-3, 4);
                Assert.That(v, Is.InRange(-3, 3));
                sawMin |= v == -3;
                sawMax |= v == 3;
            }
            Assert.IsTrue(sawMin && sawMax);
        }

        [Test]
        public void RangeInt_EmptyRange_ReturnsMin()
        {
            var r = new SeededRandom(7);
            Assert.AreEqual(5, r.Range(5, 5));
            Assert.AreEqual(5, r.Range(5, 2));
        }

        [Test]
        public void RangeInt_IsRoughlyUniform()
        {
            var r = new SeededRandom(99);
            var counts = new int[6];
            const int n = 60000;
            for (int i = 0; i < n; i++) counts[r.Range(0, 6)]++;
            foreach (int c in counts) Assert.That(c, Is.InRange(n / 6 * 0.95, n / 6 * 1.05));
        }

        [Test]
        public void Value_IsInZeroOneHalfOpen()
        {
            var r = new SeededRandom(3);
            for (int i = 0; i < 10000; i++)
            {
                float v = r.Value;
                Assert.That(v, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            }
        }

        [Test]
        public void Shuffle_IsPermutation()
        {
            var r = new SeededRandom(11);
            var list = Enumerable.Range(0, 50).ToList();
            r.Shuffle(list);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 50), list);
            CollectionAssert.AreNotEqual(Enumerable.Range(0, 50), list);
        }

        [Test]
        public void Sample_ReturnsDistinctItems_AndDoesNotModifySource()
        {
            var r = new SeededRandom(5);
            var source = Enumerable.Range(0, 10).ToList();
            var result = new List<int>();
            r.Sample(source, 4, result);
            Assert.AreEqual(4, result.Count);
            CollectionAssert.AllItemsAreUnique(result);
            CollectionAssert.AreEqual(Enumerable.Range(0, 10), source);

            r.Sample(source, 99, result); // xin nhiều hơn số có → trả về tất cả
            Assert.AreEqual(10, result.Count);
        }

        [Test]
        public void WeightedIndex_NeverPicksZeroWeight()
        {
            var r = new SeededRandom(8);
            var weights = new List<float> { 0f, 1f, 0f, 3f };
            int ones = 0, threes = 0;
            for (int i = 0; i < 4000; i++)
            {
                int idx = r.WeightedIndex(weights);
                Assert.That(idx, Is.EqualTo(1).Or.EqualTo(3));
                if (idx == 1) ones++; else threes++;
            }
            Assert.That(threes / (float)ones, Is.InRange(2.5f, 3.5f));
            Assert.AreEqual(-1, r.WeightedIndex(new List<float> { 0f, 0f }));
        }

        [Test]
        public void SeedHash_IsDeterministic_AndSaltChangesResult()
        {
            Assert.AreEqual(SeedHash.Combine(42, 1, 1), SeedHash.Combine(42, 1, 1));
            Assert.AreEqual(-1624557140, SeedHash.Combine(42, 1, 1));
            Assert.AreEqual(2003075690, SeedHash.Combine(42, 2, 1));
            Assert.AreNotEqual(SeedHash.Combine(42, 1, 1), SeedHash.Combine(42, 1, 2));
        }
    }
}
