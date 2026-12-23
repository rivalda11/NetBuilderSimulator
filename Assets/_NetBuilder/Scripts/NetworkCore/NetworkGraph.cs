using System;
using System.Collections.Generic;
using System.Linq;

namespace NetBuilder.Core
{
    public readonly struct ConnectResult
    {
        public readonly Link Link;
        public readonly string Message;
        public bool Ok => Link != null;

        ConnectResult(Link link, string message)
        {
            Link = link;
            Message = message;
        }

        public static ConnectResult Success(Link link) => new ConnectResult(link, null);
        public static ConnectResult Fail(string message) => new ConnectResult(null, message);
    }

    /// <summary>
    /// Graf jaringan fisik (node + kabel). Porting dari state networkNodes/connections di prototype HTML.
    /// Inventaris kabel tidak dicek di sini; itu tanggung jawab lapisan gameplay.
    /// </summary>
    public sealed class NetworkGraph
    {
        public const int CostPerMeter = 3000;

        readonly List<NetworkNode> nodes = new List<NetworkNode>();
        readonly List<Link> links = new List<Link>();
        int nextLinkId = 1;

        public int Budget { get; }
        public int CableQuota { get; }
        public IReadOnlyList<NetworkNode> Nodes => nodes;
        public IReadOnlyList<Link> Links => links;
        public int TotalMeters => links.Sum(l => l.Meters);
        public int TotalCost => TotalMeters * CostPerMeter;

        public NetworkGraph(int budget, int cableQuota)
        {
            Budget = budget;
            CableQuota = cableQuota;
        }

        /// <summary>Panjang kabel model dari jarak antarperangkat (sama dengan cableMeters di HTML).</summary>
        public static int CableMeters(float distance) => Math.Max(1, (int)Math.Ceiling(distance * 1.6));

        public NetworkNode AddNode(string id, NodeType type, string label, int ports)
        {
            if (GetNode(id) != null) throw new ArgumentException($"Node '{id}' sudah ada.", nameof(id));
            var node = new NetworkNode(id, type, label, ports);
            nodes.Add(node);
            return node;
        }

        public NetworkNode GetNode(string id) => nodes.Find(n => n.Id == id);
        public IEnumerable<NetworkNode> NodesOfType(NodeType type) => nodes.Where(n => n.Type == type);
        public int Degree(string id) => links.Count(l => l.A == id || l.B == id);
        public bool HasLink(string a, string b) => links.Exists(l => l.Connects(a, b));

        public ConnectResult TryConnect(string aId, string bId, int meters)
        {
            var a = GetNode(aId) ?? throw new ArgumentException($"Node '{aId}' tidak ditemukan.", nameof(aId));
            var b = GetNode(bId) ?? throw new ArgumentException($"Node '{bId}' tidak ditemukan.", nameof(bId));

            if (aId == bId) return ConnectResult.Fail("Pilihan dibatalkan. Pilih perangkat tujuan yang berbeda.");
            if (HasLink(aId, bId)) return ConnectResult.Fail("Kabel antara perangkat ini sudah terpasang.");
            if (Degree(aId) >= a.Ports || Degree(bId) >= b.Ports) return ConnectResult.Fail("Koneksi ditolak. Kuota port perangkat sudah penuh.");
            if (TotalMeters + meters > CableQuota) return ConnectResult.Fail($"Koneksi ditolak. Batas {CableQuota} meter kabel akan terlampaui.");
            if (TotalCost + meters * CostPerMeter > Budget) return ConnectResult.Fail("Koneksi ditolak. Budget kabel akan terlampaui.");

            var link = new Link("edge" + nextLinkId++, aId, bId, meters);
            links.Add(link);
            return ConnectResult.Success(link);
        }

        public bool RemoveLink(string linkId) => links.RemoveAll(l => l.Id == linkId) > 0;

        /// <summary>
        /// BFS: semua node yang dapat dijangkau dari startId, mengabaikan kabel blockedLinkId (Fault Test).
        /// Router adalah batas jaringan: ia ikut terjangkau, tetapi BFS tidak menembusnya kecuali router itu titik awalnya.
        /// </summary>
        public HashSet<string> Reachable(string startId, string blockedLinkId = null)
        {
            var seen = new HashSet<string> { startId };
            var queue = new Queue<string>();
            queue.Enqueue(startId);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (current != startId && GetNode(current)?.Type == NodeType.Router) continue;
                foreach (var link in links)
                {
                    if (link.Id == blockedLinkId) continue;
                    var next = link.Other(current);
                    if (next != null && seen.Add(next)) queue.Enqueue(next);
                }
            }
            return seen;
        }
    }
}
