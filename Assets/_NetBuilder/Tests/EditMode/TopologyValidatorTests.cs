using System.Linq;
using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    public class TopologyValidatorTests
    {
        static readonly TopologyType[] All =
            { TopologyType.Bus, TopologyType.Ring, TopologyType.Star, TopologyType.Mesh, TopologyType.Hybrid };

        [TestCaseSource(nameof(All))]
        public void ValidTopology_Passes(TopologyType topology)
        {
            var r = TopologyValidator.Validate(TestNetworks.Valid(topology), topology, terminatorsInstalled: true);
            Assert.IsTrue(r.Valid, r.Message);
        }

        [TestCaseSource(nameof(All))]
        public void MissingOneLink_Fails(TopologyType topology)
        {
            var g = TestNetworks.Valid(topology);
            g.RemoveLink(g.Links.Last().Id);
            Assert.IsFalse(TopologyValidator.Validate(g, topology, terminatorsInstalled: true).Valid);
        }

        [TestCaseSource(nameof(All))]
        public void NoCables_Fails(TopologyType topology)
        {
            Assert.IsFalse(TopologyValidator.Validate(TestNetworks.Devices(topology), topology, true).Valid);
        }

        [Test]
        public void Bus_WithoutTerminators_Fails()
        {
            var r = TopologyValidator.Validate(TestNetworks.Valid(TopologyType.Bus), TopologyType.Bus, terminatorsInstalled: false);
            Assert.IsFalse(r.Valid);
            StringAssert.Contains("terminator", r.Message);
        }

        [Test]
        public void Star_BuiltOnRingDevices_Fails()
        {
            // Pola benar untuk Ring tidak boleh lolos sebagai Star.
            Assert.IsFalse(TopologyValidator.Validate(TestNetworks.Valid(TopologyType.Ring), TopologyType.Star).Valid);
        }

        [Test]
        public void Hybrid_SwitchOnWrongRingPc_Fails()
        {
            var g = new NetworkGraph(TestNetworks.Budget, TestNetworks.CableQuota);
            g.AddNode("pc1", NodeType.PC, "PC 1", 3);
            g.AddNode("pc2", NodeType.PC, "PC 2", 3);
            g.AddNode("pc3", NodeType.PC, "PC 3", 2);
            g.AddNode("pc4", NodeType.PC, "PC 4", 1);
            g.AddNode("pc5", NodeType.PC, "PC 5", 1);
            g.AddNode("sw1", NodeType.Switch, "SWITCH", 8);
            TestNetworks.Connect(g, "pc1", "pc2"); TestNetworks.Connect(g, "pc2", "pc3"); TestNetworks.Connect(g, "pc3", "pc1");
            TestNetworks.Connect(g, "sw1", "pc2"); TestNetworks.Connect(g, "sw1", "pc4"); TestNetworks.Connect(g, "sw1", "pc5");

            var r = TopologyValidator.Validate(g, TopologyType.Hybrid);
            Assert.IsFalse(r.Valid);
            StringAssert.Contains("PC 1, 4, dan 5", r.Message);
        }

        [TestCase(TopologyType.Bus, "bus1")]
        [TestCase(TopologyType.Ring, "pc1")]
        [TestCase(TopologyType.Star, "sw1")]
        [TestCase(TopologyType.Mesh, "pc1")]
        [TestCase(TopologyType.Hybrid, "sw1")]
        public void FindRoot_MatchesPrototype(TopologyType topology, string expected)
        {
            Assert.AreEqual(expected, TopologyValidator.FindRoot(TestNetworks.Devices(topology), topology).Id);
        }
    }
}
