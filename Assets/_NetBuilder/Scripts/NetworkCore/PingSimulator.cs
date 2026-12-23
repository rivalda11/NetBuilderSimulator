using System.Collections.Generic;
using System.Linq;

namespace NetBuilder.Core
{
    public readonly struct PingResult
    {
        public readonly bool Success;
        public readonly string Message;

        PingResult(bool success, string message)
        {
            Success = success;
            Message = message;
        }

        public static PingResult Ok(string message) => new PingResult(true, message);
        public static PingResult Fail(string message) => new PingResult(false, message);
    }

    /// <summary>
    /// Ping antar-perangkat: langsung bila satu jaringan, selain itu lewat default gateway (interface router).
    /// Urutan pemeriksaan meniru apa yang benar-benar terjadi: IP asal, jaringan tujuan, gateway, jalur kabel, lalu jalur balasan.
    /// shortcut: hanya satu lompatan router (tanpa routing table/static route); perluas bila ada lab multi-router.
    /// </summary>
    public static class PingSimulator
    {
        /// <summary>Satu IP yang terpasang: milik sebuah PC (Port null) atau satu interface router.</summary>
        sealed class Address
        {
            public NetworkNode Node;
            public RouterInterface Port;
            public bool IsRouter => Port != null;
            public IPv4Config Config => IsRouter ? Port.Config : Node.Config;
            public string Label => IsRouter ? $"{Node.Label} {Port.Name}" : Node.Label;
        }

        public static PingResult Ping(NetworkGraph g, string sourceId, uint destination, string blockedLinkId = null)
        {
            var src = g.GetNode(sourceId);
            var cfg = src.Config;
            if (!cfg.IsSet) return PingResult.Fail($"{src.Label} belum punya IP address. Atur IP-nya dulu.");

            var all = Addresses(g);
            var me = all.First(a => a.Node == src && !a.IsRouter);
            var srcOwners = all.Where(a => a.Config.Ip == cfg.Ip).Select(a => a.Label).ToList();
            if (srcOwners.Count > 1)
                return PingResult.Fail($"Konflik IP: {IPv4.Format(cfg.Ip)} dipakai {string.Join(" dan ", srcOwners)}.");

            var error = Deliver(g, all, me, destination, blockedLinkId, out var target, out bool routed);
            if (error != null) return PingResult.Fail(error);

            string dst = IPv4.Format(destination);
            if (target == me) return PingResult.Ok($"Reply dari {dst} (komputer ini sendiri).");
            if (!routed && !target.Config.SameNetwork(cfg.Ip))
                return PingResult.Fail($"Request timed out: {target.Label} menganggap {IPv4.Format(cfg.Ip)} di luar jaringannya (subnet mask berbeda), jadi balasan tidak terkirim.");
            if (routed)
            {
                error = Deliver(g, all, target, cfg.Ip, blockedLinkId, out _, out _);
                if (error != null) return PingResult.Fail($"Request timed out: balasan {target.Label} tidak sampai ke {src.Label}. {error}");
            }
            int ttl = target.IsRouter ? 255 : routed ? 127 : 128; // router mengurangi TTL satu kali
            return PingResult.Ok($"Reply dari {dst}: waktu<1ms TTL={ttl}");
        }

        static List<Address> Addresses(NetworkGraph g)
        {
            var list = new List<Address>();
            foreach (var n in g.Nodes)
            {
                if (n.Type == NodeType.Router)
                    list.AddRange(n.Interfaces.Where(p => p.Config.IsSet).Select(p => new Address { Node = n, Port = p }));
                else if (n.Config.IsSet)
                    list.Add(new Address { Node = n });
            }
            return list;
        }

        /// <summary>Kirim paket dari `from` ke `dst`. Null jika sampai; selain itu alasan kegagalan untuk siswa.</summary>
        static string Deliver(NetworkGraph g, List<Address> all, Address from, uint dst, string blocked, out Address target, out bool routed)
        {
            target = null;
            routed = false;
            var cfg = from.Config;
            if (cfg.SameNetwork(dst)) return Direct(g, all, from, dst, blocked, out target);

            string dstText = IPv4.Format(dst);
            Address gw = from; // router meneruskan sendiri lewat interface lainnya
            if (!from.IsRouter)
            {
                uint gateway = from.Node.Gateway;
                string net = $"{IPv4.Format(cfg.Network)}/{IPv4.Prefix(cfg.Mask)}";
                if (gateway == 0)
                    return $"{dstText} di luar jaringan {from.Label} ({net}). Tanpa default gateway paket tidak bisa dikirim ke jaringan lain.";
                if (!cfg.SameNetwork(gateway))
                    return $"Default gateway {IPv4.Format(gateway)} tidak satu jaringan dengan {from.Label} ({net}). Gateway harus IP router di jaringan PC itu sendiri.";
                var error = Direct(g, all, from, gateway, blocked, out gw);
                if (error != null) return $"Default gateway {IPv4.Format(gateway)} tidak terjangkau. {error}";
                if (!gw.IsRouter)
                    return $"Default gateway {IPv4.Format(gateway)} adalah IP {gw.Label}. Komputer tidak meneruskan paket; gateway harus IP interface router.";
            }

            var exit = all.FirstOrDefault(a => a.Node == gw.Node && a.Config.SameNetwork(dst));
            if (exit == null)
                return $"Destination host unreachable: {gw.Node.Label} tidak punya interface di jaringan {dstText}. Atur IP interface router untuk jaringan itu.";
            routed = true;
            return Direct(g, all, exit, dst, blocked, out target);
        }

        /// <summary>Kirim di dalam satu jaringan: IP tujuan harus ada, unik, dan satu segmen kabel (tanpa melewati router).</summary>
        static string Direct(NetworkGraph g, List<Address> all, Address from, uint dst, string blocked, out Address target)
        {
            target = null;
            string dstText = IPv4.Format(dst);
            var owners = all.Where(a => a.Config.Ip == dst).ToList();
            if (owners.Count == 0) return $"Request timed out: tidak ada perangkat dengan IP {dstText}.";
            if (owners.Count > 1) return $"Konflik IP: {dstText} dipakai {string.Join(" dan ", owners.Select(a => a.Label))}.";
            target = owners[0];
            if (target != from && !Connected(g, from, target, blocked))
                return AcrossRouter(g, from, target, blocked) ?? $"Request timed out: tidak ada jalur kabel dari {from.Label} ke {target.Label}.";
            return null;
        }

        /// <summary>
        /// Pengirim mengira tujuan satu jaringan, padahal kabel tujuan ada di sisi lain router: kesalahan subnet, bukan kabel.
        /// Null bila keduanya memang tidak terhubung lewat router mana pun.
        /// </summary>
        static string AcrossRouter(NetworkGraph g, Address from, Address to, string blocked)
        {
            bool viaRouter = g.Nodes.Any(n => n.Type == NodeType.Router && g.Reachable(n.Id, blocked) is var r
                                              && r.Contains(from.Node.Id) && r.Contains(to.Node.Id));
            if (!viaRouter) return null;
            IPv4Config a = from.Config, b = to.Config;
            if (a.Mask != b.Mask)
                return $"Request timed out: subnet mask tidak cocok. {from.Label} (/{IPv4.Prefix(a.Mask)}) mengira {IPv4.Format(b.Ip)} satu jaringan sehingga mengirim langsung tanpa gateway, " +
                       $"padahal {to.Label} (/{IPv4.Prefix(b.Mask)}) berada di balik router.";
            return $"Request timed out: {from.Label} dan {to.Label} memakai jaringan yang sama ({IPv4.Format(a.Network)}/{IPv4.Prefix(a.Mask)}), padahal kabel mereka di sisi router yang berbeda. " +
                   "IP setiap perangkat harus sesuai subnet di sisi router tempat kabelnya tersambung.";
        }

        /// <summary>Interface router hanya menjangkau segmen di balik kabelnya sendiri (ke NeighborId).</summary>
        static bool Connected(NetworkGraph g, Address from, Address to, string blocked)
        {
            var segment = g.Reachable(from.IsRouter ? from.Port.NeighborId : from.Node.Id, blocked);
            if (from.IsRouter && !segment.Contains(from.Node.Id)) return false; // kabel interface itu sendiri putus
            return to.IsRouter
                ? segment.Contains(to.Port.NeighborId) && segment.Contains(to.Node.Id)
                : segment.Contains(to.Node.Id);
        }
    }
}
