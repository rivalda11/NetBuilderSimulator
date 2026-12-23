namespace NetBuilder.Gameplay
{
    /// <summary>Objek yang bisa dibidik crosshair dan diaktifkan dengan tombol E.</summary>
    public interface IInteractable
    {
        /// <summary>Teks aksi untuk HUD, misalnya "Ambil PC". Null berarti saat ini tidak bisa diinteraksi.</summary>
        string Prompt { get; }

        void Interact();
    }
}
