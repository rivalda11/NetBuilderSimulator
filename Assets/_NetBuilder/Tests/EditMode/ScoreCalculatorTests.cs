using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    public class ScoreCalculatorTests
    {
        [Test]
        public void Star_SinglePointOfFailure_LowersReliability()
        {
            // 3 kabel × 5 m = 15 m = Rp45.000 → E = 100 × (1 − 0,03) = 97
            // Setiap kabel putus memutus 1 dari 3 PC → R = 67
            // Total = 0,3×97 + 0,4×100 + 0,3×67 = 89,2 → 89
            var s = ScoreCalculator.Calculate(TestNetworks.Valid(TopologyType.Star), "sw1");
            Assert.AreEqual(97, s.Efficiency);
            Assert.AreEqual(100, s.Connectivity);
            Assert.AreEqual(67, s.Reliability);
            Assert.AreEqual(89, s.Total);
            Assert.IsTrue(s.Passed);
        }

        [Test]
        public void Mesh_IsFullyRedundant()
        {
            // 6 kabel × 5 m = 30 m = Rp90.000 → E = 94; Total = 28,2 + 40 + 30 = 98,2 → 98
            var s = ScoreCalculator.Calculate(TestNetworks.Valid(TopologyType.Mesh), "pc1");
            Assert.AreEqual(94, s.Efficiency);
            Assert.AreEqual(100, s.Reliability);
            Assert.AreEqual(98, s.Total);
        }

        [Test]
        public void Bus_BackboneRoot_Reliability75()
        {
            // Root = backbone; tiap kabel putus memutus 1 dari 4 PC → 3/4.
            Assert.AreEqual(75, ScoreCalculator.Calculate(TestNetworks.Valid(TopologyType.Bus), "bus1").Reliability);
        }

        [Test]
        public void FaultedLink_LowersConnectivity()
        {
            var g = TestNetworks.Valid(TopologyType.Star);
            var s = ScoreCalculator.Calculate(g, "sw1", g.Links[0].Id);
            Assert.AreEqual(67, s.Connectivity);
        }

        [Test]
        public void EmptyNetwork_ScoresZeroAndFails()
        {
            var s = ScoreCalculator.Calculate(TestNetworks.Devices(TopologyType.Star), "sw1");
            Assert.AreEqual(0, s.Connectivity);
            Assert.AreEqual(0, s.Reliability);
            Assert.IsFalse(s.Passed);
        }

        [Test]
        public void NoRoot_ScoresOnlyEfficiency()
        {
            var s = ScoreCalculator.Calculate(TestNetworks.Valid(TopologyType.Star), null);
            Assert.AreEqual(0, s.Connectivity);
            Assert.AreEqual(0, s.Reliability);
        }
    }
}
