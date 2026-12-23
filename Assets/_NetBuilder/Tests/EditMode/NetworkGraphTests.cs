using System;
using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    public class NetworkGraphTests
    {
        [TestCase(0f, 1)]
        [TestCase(3f, 5)]   // 3 × 1,6 = 4,8 → dibulatkan ke atas
        [TestCase(10f, 16)]
        public void CableMeters_MatchesPrototypeFormula(float distance, int expected)
        {
            Assert.AreEqual(expected, NetworkGraph.CableMeters(distance));
        }

        [Test]
        public void AddNode_DuplicateId_Throws()
        {
            var g = TestNetworks.Devices(TopologyType.Star);
            Assert.Throws<ArgumentException>(() => g.AddNode("pc1", NodeType.PC, "PC 1", 1));
        }

        [Test]
        public void TryConnect_Valid_AddsLinkAndCost()
        {
            var g = TestNetworks.Devices(TopologyType.Star);
            var r = g.TryConnect("pc1", "sw1", 4);
            Assert.IsTrue(r.Ok);
            Assert.AreEqual(1, g.Links.Count);
            Assert.AreEqual(4, g.TotalMeters);
            Assert.AreEqual(12000, g.TotalCost);
        }

        [Test]
        public void TryConnect_SameNode_Rejected()
        {
            var g = TestNetworks.Devices(TopologyType.Star);
            AssertRejected(g, "sw1", "sw1", 4, "berbeda");
        }

        [Test]
        public void TryConnect_Duplicate_RejectedInEitherDirection()
        {
            var g = TestNetworks.Devices(TopologyType.Mesh);
            TestNetworks.Connect(g, "pc1", "pc2");
            AssertRejected(g, "pc2", "pc1", 4, "sudah terpasang");
        }

        [Test]
        public void TryConnect_PortFull_Rejected()
        {
            var g = TestNetworks.Devices(TopologyType.Star); // PC hanya 1 port
            TestNetworks.Connect(g, "pc1", "sw1");
            AssertRejected(g, "pc1", "pc2", 4, "port");
        }

        [Test]
        public void TryConnect_OverCableQuota_Rejected()
        {
            var g = TestNetworks.Devices(TopologyType.Star);
            AssertRejected(g, "pc1", "sw1", TestNetworks.CableQuota + 1, "meter");
        }

        [Test]
        public void TryConnect_OverBudget_Rejected()
        {
            var g = new NetworkGraph(budget: 10000, cableQuota: 120);
            g.AddNode("a", NodeType.PC, "A", 1);
            g.AddNode("b", NodeType.PC, "B", 1);
            AssertRejected(g, "a", "b", 4, "Budget"); // 4 m × Rp3.000 = Rp12.000
        }

        [Test]
        public void TryConnect_UnknownNode_Throws()
        {
            var g = TestNetworks.Devices(TopologyType.Star);
            Assert.Throws<ArgumentException>(() => g.TryConnect("pc1", "nope", 4));
        }

        [Test]
        public void RemoveLink_FreesPortAndKeepsIdsUnique()
        {
            var g = TestNetworks.Devices(TopologyType.Star);
            var first = g.TryConnect("pc1", "sw1", 4).Link;
            var second = g.TryConnect("pc2", "sw1", 4).Link;

            Assert.IsTrue(g.RemoveLink(first.Id));
            Assert.IsFalse(g.RemoveLink(first.Id));
            Assert.AreEqual(0, g.Degree("pc1"));

            var again = g.TryConnect("pc1", "sw1", 4);
            Assert.IsTrue(again.Ok, again.Message);
            Assert.AreNotEqual(second.Id, again.Link.Id);
        }

        [Test]
        public void Reachable_Ring_SurvivesOneBrokenLink()
        {
            var g = TestNetworks.Valid(TopologyType.Ring);
            Assert.AreEqual(4, g.Reachable("pc1", g.Links[0].Id).Count);
        }

        [Test]
        public void Reachable_Star_LosesPcBehindBrokenLink()
        {
            var g = TestNetworks.Valid(TopologyType.Star);
            var broken = g.Links[0]; // pc1 ↔ sw1
            var reach = g.Reachable("sw1", broken.Id);
            Assert.AreEqual(3, reach.Count);
            Assert.IsFalse(reach.Contains("pc1"));
        }

        static void AssertRejected(NetworkGraph g, string a, string b, int meters, string messagePart)
        {
            int before = g.Links.Count;
            var r = g.TryConnect(a, b, meters);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains(messagePart, r.Message);
            Assert.AreEqual(before, g.Links.Count);
        }
    }
}
