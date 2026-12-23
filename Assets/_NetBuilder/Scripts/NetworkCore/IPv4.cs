namespace NetBuilder.Core
{
    /// <summary>Alamat IPv4 + subnet mask satu perangkat. Mask 0 = belum diatur.</summary>
    public readonly struct IPv4Config
    {
        public readonly uint Ip;
        public readonly uint Mask;

        public IPv4Config(uint ip, uint mask)
        {
            Ip = ip;
            Mask = mask;
        }

        public bool IsSet => Mask != 0;
        public uint Network => Ip & Mask;
        public bool SameNetwork(uint other) => (other & Mask) == Network;
        public override string ToString() => IsSet ? $"{IPv4.Format(Ip)}/{IPv4.Prefix(Mask)}" : "(belum diatur)";
    }

    /// <summary>
    /// Parser dan validasi IPv4 yang ketat untuk pembelajaran. Tidak memakai System.Net.IPAddress karena
    /// ia menerima bentuk singkat seperti "10.1" yang justru membingungkan siswa.
    /// </summary>
    public static class IPv4
    {
        /// <summary>Tepat empat oktet desimal 0–255 dipisah titik, tanpa nol di depan (misalnya "010").</summary>
        public static bool TryParse(string text, out uint value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            var parts = text.Split('.');
            if (parts.Length != 4) return false;
            foreach (var part in parts)
            {
                if (part.Length == 0 || part.Length > 3 || (part.Length > 1 && part[0] == '0')) return false;
                int octet = 0;
                foreach (char c in part)
                {
                    if (c < '0' || c > '9') return false;
                    octet = octet * 10 + (c - '0');
                }
                if (octet > 255) return false;
                value = (value << 8) | (uint)octet;
            }
            return true;
        }

        public static string Format(uint v) => $"{v >> 24}.{(v >> 16) & 255}.{(v >> 8) & 255}.{v & 255}";

        public static int Prefix(uint mask)
        {
            int n = 0;
            for (; mask != 0; mask <<= 1) n++;
            return n;
        }

        static uint MaskFromPrefix(int prefix) => prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);

        /// <summary>Menerima "255.255.255.0", "/24", atau "24". Untuk host: prefix /1–/30.</summary>
        public static bool TryParseMask(string text, out uint mask, out string error)
        {
            mask = 0;
            error = null;
            text = text?.Trim() ?? "";
            var digits = text.StartsWith("/") ? text.Substring(1) : text;
            if (digits.Length > 0 && digits.Length <= 2 && int.TryParse(digits, out int prefix))
            {
                if (prefix < 1 || prefix > 30)
                {
                    error = "Prefix subnet untuk komputer harus /1 sampai /30.";
                    return false;
                }
                mask = MaskFromPrefix(prefix);
                return true;
            }
            if (!TryParse(text, out mask))
            {
                error = "Subnet mask tidak valid. Contoh: 255.255.255.0 atau /24.";
                return false;
            }
            uint inverted = ~mask;
            if ((inverted & (inverted + 1)) != 0) // bit 1 harus berurutan dari kiri, misalnya 255.0.255.0 tidak sah
            {
                error = "Subnet mask tidak sah: bit 1 harus berurutan dari kiri (contoh sah: 255.255.255.0).";
                mask = 0;
                return false;
            }
            int p = Prefix(mask);
            if (p < 1 || p > 30)
            {
                error = "Subnet mask untuk komputer harus antara /1 dan /30 (contoh: 255.255.255.0).";
                mask = 0;
                return false;
            }
            return true;
        }

        /// <summary>"192.168.10.0/24" → alamat jaringan dan mask.</summary>
        public static bool TryParseCidr(string text, out IPv4Config network)
        {
            network = default;
            var parts = text?.Split('/');
            if (parts == null || parts.Length != 2 || !TryParse(parts[0], out var ip) || !TryParseMask(parts[1], out var mask, out _)) return false;
            network = new IPv4Config(ip & mask, mask);
            return true;
        }

        /// <summary>Null jika ip boleh dipakai komputer pada mask itu; selain itu pesan kesalahan untuk siswa.</summary>
        public static string ValidateHost(uint ip, uint mask)
        {
            uint first = ip >> 24;
            if (first == 0) return "Alamat yang diawali 0 tidak boleh dipakai komputer.";
            if (first == 127) return "127.x.x.x adalah alamat loopback (komputer itu sendiri), tidak boleh dipakai di jaringan.";
            if (first >= 224) return "Alamat 224 ke atas adalah multicast/eksperimen, tidak boleh dipakai komputer.";
            if ((ip & ~mask) == 0) return $"{Format(ip)} adalah ALAMAT JARINGAN (bagian host semua 0), tidak boleh dipakai komputer.";
            if ((ip & ~mask) == ~mask) return $"{Format(ip)} adalah ALAMAT BROADCAST (bagian host semua 1), tidak boleh dipakai komputer.";
            return null;
        }
    }
}
