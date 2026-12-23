using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    public class IPv4Tests
    {
        [TestCase("192.168.10.5", 0xC0A80A05u)]
        [TestCase("0.0.0.0", 0u)]
        [TestCase("255.255.255.255", 0xFFFFFFFFu)]
        public void TryParse_Valid(string text, uint expected)
        {
            Assert.IsTrue(IPv4.TryParse(text, out var v));
            Assert.AreEqual(expected, v);
            Assert.AreEqual(text, IPv4.Format(v));
        }

        [TestCase("")]
        [TestCase("192.168.1")]      // kurang oktet
        [TestCase("10.1")]           // bentuk singkat yang diterima IPAddress.Parse
        [TestCase("192.168.1.256")]  // oktet > 255
        [TestCase("192.168.01.5")]   // nol di depan
        [TestCase("192.168.1.5.")]
        [TestCase("192.168.1.a")]
        [TestCase(" 192.168.1.5")]
        public void TryParse_Invalid(string text)
        {
            Assert.IsFalse(IPv4.TryParse(text, out _));
        }

        [TestCase("255.255.255.0", 24)]
        [TestCase("/24", 24)]
        [TestCase("24", 24)]
        [TestCase("255.255.255.192", 26)]
        [TestCase("255.0.0.0", 8)]
        public void TryParseMask_Valid(string text, int prefix)
        {
            Assert.IsTrue(IPv4.TryParseMask(text, out var mask, out var error), error);
            Assert.AreEqual(prefix, IPv4.Prefix(mask));
        }

        [TestCase("255.0.255.0")]      // bit tidak berurutan
        [TestCase("255.255.255.255")]  // /32: tidak ada ruang host
        [TestCase("255.255.255.254")]  // /31
        [TestCase("0.0.0.0")]
        [TestCase("/31")]
        [TestCase("33")]
        [TestCase("abc")]
        public void TryParseMask_Invalid(string text)
        {
            Assert.IsFalse(IPv4.TryParseMask(text, out _, out var error));
            Assert.IsNotNull(error);
        }

        [TestCase("192.168.10.5", "255.255.255.0", null)]
        [TestCase("192.168.10.0", "255.255.255.0", "JARINGAN")]
        [TestCase("192.168.10.255", "255.255.255.0", "BROADCAST")]
        [TestCase("192.168.10.63", "255.255.255.192", "BROADCAST")]
        [TestCase("192.168.10.64", "255.255.255.192", "JARINGAN")]
        [TestCase("127.0.0.1", "255.0.0.0", "loopback")]
        [TestCase("0.1.2.3", "255.0.0.0", "diawali 0")]
        [TestCase("224.0.0.5", "255.255.255.0", "multicast")]
        public void ValidateHost(string ip, string mask, string expectedPart)
        {
            IPv4.TryParse(ip, out var i);
            IPv4.TryParseMask(mask, out var m, out _);
            var error = IPv4.ValidateHost(i, m);
            if (expectedPart == null) Assert.IsNull(error);
            else StringAssert.Contains(expectedPart, error);
        }

        [Test]
        public void TryParseCidr_NormalizesToNetworkAddress()
        {
            Assert.IsTrue(IPv4.TryParseCidr("192.168.10.77/24", out var net));
            Assert.AreEqual("192.168.10.0/24", net.ToString());
        }
    }
}
