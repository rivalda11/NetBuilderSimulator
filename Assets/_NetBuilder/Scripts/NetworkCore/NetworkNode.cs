using System.Collections.Generic;

namespace NetBuilder.Core
{
    public enum NodeType { PC, Switch, Bus, Router }

    /// <summary>Satu port router: punya IP sendiri dan tersambung kabel ke satu perangkat tetangga (biasanya switch).</summary>
    public sealed class RouterInterface
    {
        public string Name { get; }
        public string NeighborId { get; }
        public IPv4Config Config { get; set; }

        public RouterInterface(string name, string neighborId)
        {
            Name = name;
            NeighborId = neighborId;
        }
    }

    public sealed class NetworkNode
    {
        public string Id { get; }
        public NodeType Type { get; }
        public string Label { get; }
        public int Ports { get; }
        /// <summary>IP + subnet mask (hanya dipakai PC; switch/bus perangkat lapis 2, router memakai Interfaces).</summary>
        public IPv4Config Config { get; set; }
        /// <summary>Default gateway PC; 0 = belum diatur.</summary>
        public uint Gateway { get; set; }
        /// <summary>Interface router (kosong untuk perangkat lain).</summary>
        public List<RouterInterface> Interfaces { get; } = new List<RouterInterface>();

        public NetworkNode(string id, NodeType type, string label, int ports)
        {
            Id = id;
            Type = type;
            Label = label;
            Ports = ports;
        }
    }
}
