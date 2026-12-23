using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    /// <summary>Lab 8: blok 192.168.30.0/24 dibagi dua subnet /25 yang dihubungkan satu router.</summary>
    public class SubnettingTests
    {
        const string Half = "255.255.255.128";

        static uint Ip(string ip)
        {
            IPv4.TryParse(ip, out var v);
            return v;
        }

        static IPv4Config Cfg(string ip, string mask = Half)
        {
            IPv4.TryParseMask(mask, out var m, out _);
            return new IPv4Config(Ip(ip), m);
        }

        /// <summary>pc1, pc2 — swA — r1 — swB — pc3, pc4; semuanya benar (A = .0/25, B = .128/25).</summary>
        static NetworkGraph Subnetted()
        {
            var g = new NetworkGraph(TestNetworks.Budget, TestNetworks.CableQuota);
            for (int i = 1; i <= 4; i++) g.AddNode("pc" + i, NodeType.PC, "PC " + i, 1);
            g.AddNode("swA", NodeType.Switch, "SWITCH A", 8);
            g.AddNode("swB", NodeType.Switch, "SWITCH B", 8);
            var r = g.AddNode("r1", NodeType.Router, "ROUTER", 2);
            r.Interfaces.Add(new RouterInterface("Gi0/0", "swA") { Config = Cfg("192.168.30.1") });
            r.Interfaces.Add(new RouterInterface("Gi0/1", "swB") { Config = Cfg("192.168.30.129") });
            foreach (var (a, b) in new[] { ("pc1", "swA"), ("pc2", "swA"), ("swA", "r1"), ("r1", "swB"), ("swB", "pc3"), ("swB", "pc4") })
                Assert.IsTrue(g.TryConnect(a, b, 2).Ok);
            Set(g, "pc1", "192.168.30.10", "192.168.30.1");
            Set(g, "pc2", "192.168.30.20", "192.168.30.1");
            Set(g, "pc3", "192.168.30.140", "192.168.30.129");
            Set(g, "pc4", "192.168.30.150", "192.168.30.129");
            return g;
        }

        static void Set(NetworkGraph g, string id, string ip, string gateway, string mask = Half)
        {
            var n = g.GetNode(id);
            n.Config = Cfg(ip, mask);
            n.Gateway = Ip(gateway);
        }

        [Test]
        public void TwoHalves_RouteThroughRouter()
        {
            var r = PingSimulator.Ping(Subnetted(), "pc1", Ip("192.168.30.150"));
            Assert.IsTrue(r.Success, r.Message);
            StringAssert.Contains("TTL=127", r.Message);
        }

        [Test]
        public void WrongMask_ExplainsSubnetMask()
        {
            var g = Subnetted();
            Set(g, "pc2", "192.168.30.20", "192.168.30.1", "255.255.255.0");
            var r = PingSimulator.Ping(g, "pc2", Ip("192.168.30.140"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("subnet mask tidak cocok", r.Message);
        }

        [Test]
        public void IpInOtherHalf_ExplainsWrongSide()
        {
            var g = Subnetted();
            Set(g, "pc4", "192.168.30.100", "192.168.30.129"); // kabel di sisi B, IP milik A
            var r = PingSimulator.Ping(g, "pc1", Ip("192.168.30.100"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("sisi router yang berbeda", r.Message);
        }

        [Test]
        public void CableCut_StillReportsCable()
        {
            var g = Subnetted();
            var r = PingSimulator.Ping(g, "pc1", Ip("192.168.30.20"), g.Links[0].Id); // pc1–swA putus
            Assert.IsFalse(r.Success);
            StringAssert.Contains("tidak ada jalur kabel", r.Message);
        }
    }
}
