using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    /// <summary>Lab 7: dua jaringan (10.x kiri, 20.x kanan) dihubungkan satu router.</summary>
    public class RoutingTests
    {
        static IPv4Config Cfg(string ip, string mask = "255.255.255.0")
        {
            IPv4.TryParse(ip, out var i);
            IPv4.TryParseMask(mask, out var m, out _);
            return new IPv4Config(i, m);
        }

        static uint Ip(string ip)
        {
            IPv4.TryParse(ip, out var v);
            return v;
        }

        /// <summary>pc1, pc2 — swA — r1 (Gi0/0 → swA, Gi0/1 → swB) — swB — pc3, pc4, semuanya sudah dikonfigurasi benar.</summary>
        static NetworkGraph Routed()
        {
            var g = new NetworkGraph(TestNetworks.Budget, TestNetworks.CableQuota);
            for (int i = 1; i <= 4; i++) g.AddNode("pc" + i, NodeType.PC, "PC " + i, 1);
            g.AddNode("swA", NodeType.Switch, "SWITCH A", 8);
            g.AddNode("swB", NodeType.Switch, "SWITCH B", 8);
            var r = g.AddNode("r1", NodeType.Router, "ROUTER", 2);
            r.Interfaces.Add(new RouterInterface("Gi0/0", "swA") { Config = Cfg("192.168.10.1") });
            r.Interfaces.Add(new RouterInterface("Gi0/1", "swB") { Config = Cfg("192.168.20.1") });
            foreach (var (a, b) in new[] { ("pc1", "swA"), ("pc2", "swA"), ("swA", "r1"), ("r1", "swB"), ("swB", "pc3"), ("swB", "pc4") })
                Assert.IsTrue(g.TryConnect(a, b, 2).Ok);

            Set(g, "pc1", "192.168.10.2", "192.168.10.1");
            Set(g, "pc2", "192.168.10.3", "192.168.10.1");
            Set(g, "pc3", "192.168.20.2", "192.168.20.1");
            Set(g, "pc4", "192.168.20.3", "192.168.20.1");
            return g;
        }

        static void Set(NetworkGraph g, string id, string ip, string gateway)
        {
            var n = g.GetNode(id);
            n.Config = Cfg(ip);
            n.Gateway = gateway == null ? 0 : Ip(gateway);
        }

        static PingResult Ping(NetworkGraph g, string from, string to, string blocked = null) => PingSimulator.Ping(g, from, Ip(to), blocked);

        [Test]
        public void RouterIsSegmentBoundary()
        {
            var reach = Routed().Reachable("pc1");
            Assert.IsTrue(reach.Contains("r1"));
            Assert.IsFalse(reach.Contains("pc3"));
            Assert.IsTrue(Routed().Reachable("r1").Contains("pc3"), "BFS dari router sendiri menjangkau kedua sisi");
        }

        [Test]
        public void OtherNetwork_ThroughGateway_Replies()
        {
            var r = Ping(Routed(), "pc1", "192.168.20.3");
            Assert.IsTrue(r.Success, r.Message);
            StringAssert.Contains("TTL=127", r.Message);
        }

        [Test]
        public void SameNetwork_StillDirect()
        {
            var r = Ping(Routed(), "pc1", "192.168.10.3");
            Assert.IsTrue(r.Success, r.Message);
            StringAssert.Contains("TTL=128", r.Message);
        }

        [Test]
        public void PingOwnGateway_RouterReplies()
        {
            var r = Ping(Routed(), "pc1", "192.168.10.1");
            Assert.IsTrue(r.Success, r.Message);
            StringAssert.Contains("TTL=255", r.Message);
        }

        [Test]
        public void PingFarRouterInterface_Replies()
        {
            Assert.IsTrue(Ping(Routed(), "pc1", "192.168.20.1").Success);
        }

        [Test]
        public void MissingGateway_Fails()
        {
            var g = Routed();
            Set(g, "pc1", "192.168.10.2", null);
            var r = Ping(g, "pc1", "192.168.20.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("default gateway", r.Message);
        }

        [Test]
        public void GatewayInOtherNetwork_Fails()
        {
            var g = Routed();
            Set(g, "pc1", "192.168.10.2", "192.168.20.1");
            var r = Ping(g, "pc1", "192.168.20.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("tidak satu jaringan", r.Message);
        }

        [Test]
        public void GatewayPointingToPc_Fails()
        {
            var g = Routed();
            Set(g, "pc1", "192.168.10.2", "192.168.10.3");
            var r = Ping(g, "pc1", "192.168.20.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("tidak meneruskan paket", r.Message);
        }

        [Test]
        public void UnknownGateway_TimesOut()
        {
            var g = Routed();
            Set(g, "pc1", "192.168.10.2", "192.168.10.254");
            var r = Ping(g, "pc1", "192.168.20.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("tidak ada perangkat", r.Message);
        }

        [Test]
        public void RouterWithoutInterfaceInDestination_Unreachable()
        {
            var g = Routed();
            g.GetNode("r1").Interfaces[1].Config = default;
            var r = Ping(g, "pc1", "192.168.20.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("tidak punya interface", r.Message);
        }

        [Test]
        public void SwappedInterfaceIps_GatewayNotOnSegment()
        {
            var g = Routed();
            var r1 = g.GetNode("r1");
            r1.Interfaces[0].Config = Cfg("192.168.20.1"); // Gi0/0 tersambung ke switch kiri, tetapi diberi IP jaringan kanan
            r1.Interfaces[1].Config = Cfg("192.168.10.1");
            var r = Ping(g, "pc1", "192.168.20.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("sisi router yang berbeda", r.Message); // kesalahan IP, bukan kabel
        }

        [Test]
        public void ReplyNeedsGatewayOnTarget()
        {
            var g = Routed();
            Set(g, "pc3", "192.168.20.2", null);
            var r = Ping(g, "pc1", "192.168.20.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("balasan", r.Message);
        }

        [Test]
        public void RouterCableCut_Fails()
        {
            var g = Routed();
            var r = Ping(g, "pc1", "192.168.20.2", g.Links[3].Id); // r1 ↔ swB diputus
            Assert.IsFalse(r.Success);
        }

        [Test]
        public void RouterInterfaceIp_CountsForConflicts()
        {
            var g = Routed();
            Set(g, "pc2", "192.168.10.1", "192.168.10.1");
            var r = Ping(g, "pc2", "192.168.10.2");
            Assert.IsFalse(r.Success);
            StringAssert.Contains("Konflik IP", r.Message);
        }
    }
}
