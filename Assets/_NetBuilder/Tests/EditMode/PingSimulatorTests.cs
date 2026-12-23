using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    public class PingSimulatorTests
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

        /// <summary>Star 3 PC + switch, PC 1 dan PC 2 di 192.168.10.0/24.</summary>
        static NetworkGraph Star()
        {
            var g = TestNetworks.Valid(TopologyType.Star);
            g.GetNode("pc1").Config = Cfg("192.168.10.2");
            g.GetNode("pc2").Config = Cfg("192.168.10.3");
            return g;
        }

        [Test]
        public void SameNetwork_ThroughSwitch_Replies()
        {
            var r = PingSimulator.Ping(Star(), "pc1", Ip("192.168.10.3"));
            Assert.IsTrue(r.Success, r.Message);
        }

        [Test]
        public void SourceWithoutIp_Fails()
        {
            var r = PingSimulator.Ping(Star(), "pc3", Ip("192.168.10.2"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("belum punya IP", r.Message);
        }

        [Test]
        public void DestinationOutsideNetwork_NeedsGateway()
        {
            var g = Star();
            g.GetNode("pc3").Config = Cfg("192.168.20.4");
            var r = PingSimulator.Ping(g, "pc1", Ip("192.168.20.4"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("gateway", r.Message);
        }

        [Test]
        public void UnknownHost_TimesOut()
        {
            var r = PingSimulator.Ping(Star(), "pc1", Ip("192.168.10.99"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("tidak ada perangkat", r.Message);
        }

        [Test]
        public void DuplicateIp_IsConflict()
        {
            var g = Star();
            g.GetNode("pc3").Config = Cfg("192.168.10.3");
            var r = PingSimulator.Ping(g, "pc1", Ip("192.168.10.3"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("Konflik IP", r.Message);
        }

        [Test]
        public void NoCablePath_TimesOut()
        {
            var g = Star();
            var r = PingSimulator.Ping(g, "pc1", Ip("192.168.10.3"), g.Links[1].Id); // pc2 ↔ sw1 diputus
            Assert.IsFalse(r.Success);
            StringAssert.Contains("jalur kabel", r.Message);
        }

        [Test]
        public void ReplyFails_WhenDestinationMaskDiffers()
        {
            // PC 1 /24 menganggap 192.168.10.130 satu jaringan, tetapi PC 2 /26 (192.168.10.128–191) menganggap PC 1 di luar.
            var g = Star();
            g.GetNode("pc2").Config = Cfg("192.168.10.130", "255.255.255.192");
            var r = PingSimulator.Ping(g, "pc1", Ip("192.168.10.130"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("subnet mask berbeda", r.Message);
        }
    }
}
