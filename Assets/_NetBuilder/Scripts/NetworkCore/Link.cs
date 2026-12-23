namespace NetBuilder.Core
{
    /// <summary>Satu kabel UTP antara dua node.</summary>
    public sealed class Link
    {
        public string Id { get; }
        public string A { get; }
        public string B { get; }
        public int Meters { get; }

        public Link(string id, string a, string b, int meters)
        {
            Id = id;
            A = a;
            B = b;
            Meters = meters;
        }

        public bool Connects(string x, string y) => (A == x && B == y) || (A == y && B == x);

        /// <summary>Ujung lain dari kabel, atau null jika kabel tidak menyentuh node tersebut.</summary>
        public string Other(string nodeId) => A == nodeId ? B : B == nodeId ? A : null;
    }
}
