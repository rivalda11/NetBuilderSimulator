using NUnit.Framework;

namespace NetBuilder.Core.Tests
{
    /// <summary>Jaringan contoh sesuai slot LEVELS di prototype HTML (jumlah perangkat dan port).</summary>
    static class TestNetworks
    {
        public const int Budget = 1500000;
        public const int CableQuota = 120;
        public const int Meters = 5;

        public static NetworkGraph Devices(TopologyType topology)
        {
            var g = new NetworkGraph(Budget, CableQuota);
            switch (topology)
            {
                case TopologyType.Bus:
                    for (int i = 1; i <= 4; i++) g.AddNode("pc" + i, NodeType.PC, "PC " + i, 1);
                    g.AddNode("bus1", NodeType.Bus, "BACKBONE", 8);
                    break;
                case TopologyType.Ring:
                    for (int i = 1; i <= 4; i++) g.AddNode("pc" + i, NodeType.PC, "PC " + i, 2);
                    break;
                case TopologyType.Star:
                    for (int i = 1; i <= 3; i++) g.AddNode("pc" + i, NodeType.PC, "PC " + i, 1);
                    g.AddNode("sw1", NodeType.Switch, "SWITCH", 8);
                    break;
                case TopologyType.Mesh:
                    for (int i = 1; i <= 4; i++) g.AddNode("pc" + i, NodeType.PC, "PC " + i, 3);
                    break;
                case TopologyType.Hybrid:
                    g.AddNode("pc1", NodeType.PC, "PC 1", 3);
                    g.AddNode("pc2", NodeType.PC, "PC 2", 2);
                    g.AddNode("pc3", NodeType.PC, "PC 3", 2);
                    g.AddNode("pc4", NodeType.PC, "PC 4", 1);
                    g.AddNode("pc5", NodeType.PC, "PC 5", 1);
                    g.AddNode("sw1", NodeType.Switch, "SWITCH", 8);
                    break;
            }
            return g;
        }

        public static NetworkGraph Valid(TopologyType topology)
        {
            var g = Devices(topology);
            switch (topology)
            {
                case TopologyType.Bus:
                    for (int i = 1; i <= 4; i++) Connect(g, "pc" + i, "bus1");
                    break;
                case TopologyType.Ring:
                    Connect(g, "pc1", "pc2"); Connect(g, "pc2", "pc3"); Connect(g, "pc3", "pc4"); Connect(g, "pc4", "pc1");
                    break;
                case TopologyType.Star:
                    for (int i = 1; i <= 3; i++) Connect(g, "pc" + i, "sw1");
                    break;
                case TopologyType.Mesh:
                    for (int i = 1; i <= 4; i++)
                        for (int j = i + 1; j <= 4; j++) Connect(g, "pc" + i, "pc" + j);
                    break;
                case TopologyType.Hybrid:
                    Connect(g, "pc1", "pc2"); Connect(g, "pc2", "pc3"); Connect(g, "pc3", "pc1");
                    Connect(g, "sw1", "pc1"); Connect(g, "sw1", "pc4"); Connect(g, "sw1", "pc5");
                    break;
            }
            return g;
        }

        public static void Connect(NetworkGraph g, string a, string b)
        {
            var result = g.TryConnect(a, b, Meters);
            Assert.IsTrue(result.Ok, result.Message);
        }
    }
}
