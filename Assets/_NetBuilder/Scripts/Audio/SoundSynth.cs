using System;
using System.Collections.Generic;
using UnityEngine;

namespace NetBuilder.Audio
{
    /// <summary>
    /// Semua suara dibuat dari rumus (sintesis) saat game mulai: tanpa file audio, lisensi aman, ukuran build kecil.
    /// Klip di AudioManager (Inspector) tetap didahulukan bila suatu saat diisi rekaman asli.
    /// </summary>
    public static class SoundSynth
    {
        const int Rate = 44100;
        const float Tau = Mathf.PI * 2f;
        static readonly System.Random rng = new System.Random(11);

        static float Noise() => (float)rng.NextDouble() * 2f - 1f;
        static float Sine(float hz, float t) => Mathf.Sin(Tau * hz * t);
        static float Midi(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

        /// <summary>Naik cepat lalu meluruh eksponensial; nol sebelum t = 0.</summary>
        static float Env(float t, float attack, float decay) =>
            t < 0f ? 0f : t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);

        /// <summary>Nada lonceng lembut: dasar + harmonik ke-2 dan ke-3 yang lebih cepat hilang.</summary>
        static float Bell(float hz, float t, float decay) =>
            t < 0f ? 0f : (Sine(hz, t) + 0.35f * Sine(hz * 2f, t) * Mathf.Exp(-t / (decay * 0.5f)) + 0.12f * Sine(hz * 3f, t)) * Env(t, 0.004f, decay);

        static AudioClip Clip(string name, float seconds, Func<float, float> sample, int rate = Rate)
        {
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)rate), -1f, 1f);
            // Ekor 5 ms dipudarkan agar tidak ada bunyi "klik" di akhir klip.
            int fade = Mathf.Min(n, rate / 200);
            for (int i = 0; i < fade; i++) data[n - 1 - i] *= i / (float)fade;
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static Dictionary<SoundId, AudioClip[]> Effects()
        {
            var fx = new Dictionary<SoundId, AudioClip[]>
            {
                [SoundId.UiClick] = new[] { Clip("Klik UI", 0.07f, t => 0.45f * Sine(1800f, t) * Env(t, 0.001f, 0.012f) + 0.2f * Sine(900f, t) * Env(t, 0.001f, 0.02f)) },
                [SoundId.Hover] = new[] { Clip("Hover UI", 0.04f, t => 0.12f * Sine(2600f, t) * Env(t, 0.001f, 0.006f)) },
                [SoundId.Switch] = new[] { Clip("Saklar", 0.09f, t => 0.6f * Noise() * (Env(t, 0.0005f, 0.004f) + 0.6f * Env(t - 0.035f, 0.0005f, 0.003f))) },
                [SoundId.Pickup] = new[] { Clip("Ambil", 0.4f, t => 0.35f * (Bell(660f, t, 0.08f) + Bell(990f, t - 0.08f, 0.12f))) },
                [SoundId.Place] = new[] { Clip("Pasang", 0.25f, t => 0.8f * Sine(180f - 90f * Mathf.Min(t / 0.08f, 1f), t) * Env(t, 0.002f, 0.05f) + 0.25f * Noise() * Env(t, 0.0005f, 0.006f)) },
                [SoundId.CablePlug] = new[] { Clip("Colok RJ45", 0.08f, t => 0.5f * Noise() * (Env(t, 0.0003f, 0.003f) + 0.5f * Env(t - 0.025f, 0.0003f, 0.002f)) + 0.2f * Sine(3200f, t) * Env(t, 0.001f, 0.008f)) },
                [SoundId.Reject] = new[] { Clip("Tolak", 0.32f, t => 0.22f * Mathf.Sign(Sine(140f, t)) * (t < 0.12f || (t > 0.17f && t < 0.29f) ? 1f : 0f)) },
                [SoundId.PingOk] = new[] { Clip("Ping Berhasil", 0.45f, t => 0.32f * (Bell(1047f, t, 0.07f) + Bell(1568f, t - 0.12f, 0.12f))) },
                [SoundId.PingFail] = new[] { Clip("Ping Gagal", 0.55f, t => 0.3f * (Bell(523f, t, 0.1f) + Bell(392f, t - 0.18f, 0.16f))) },
                [SoundId.Fault] = new[] { Clip("Kabel Putus", 0.6f, t => 0.45f * Noise() * Env(t, 0.001f, 0.15f) * (Noise() > 0.3f ? 1f : 0.2f) + 0.2f * Sine(60f, t) * Env(t, 0.01f, 0.25f)) },
                [SoundId.LevelComplete] = new[] { Clip("Lab Selesai", 2.2f, t =>
                {
                    float s = 0f;
                    int[] arp = { 72, 76, 79, 84 }; // C5 E5 G5 C6
                    for (int i = 0; i < arp.Length; i++) s += Bell(Midi(arp[i]), t - i * 0.11f, 0.35f);
                    foreach (int n in new[] { 60, 64, 67, 72 }) s += 0.6f * Bell(Midi(n), t - 0.5f, 0.9f); // akor penutup
                    return 0.11f * s; // 8 nada bertumpuk: diperkecil agar tidak pecah (clipping)
                }) },
                // Detak jam dinding: "tik" kayu pendek, dipakai tiap detik pada 30 detik terakhir.
                [SoundId.ClockTick] = new[] { Clip("Detak Jam", 0.08f, t => 0.5f * Sine(1900f, t) * Env(t, 0.0005f, 0.01f) + 0.35f * Noise() * Env(t, 0.0003f, 0.003f)) },
                // Bunyi pengumuman sekolah "ding-dong-ding": sisa waktu 1 menit.
                [SoundId.TimeWarning] = new[] { Clip("Peringatan Waktu", 1.9f, t =>
                    0.3f * (Bell(Midi(76), t, 0.45f) + Bell(Midi(72), t - 0.35f, 0.45f) + Bell(Midi(79), t - 0.7f, 0.7f))) },
                // Bel listrik sekolah: palu memukul lonceng logam 25 kali/detik selama ±1,6 detik, lalu meluruh.
                [SoundId.TimeUp] = new[] { Clip("Bel Waktu Habis", 2.2f, t =>
                {
                    float hammer = Mathf.Sqrt(Mathf.Abs(Sine(25f, t)));
                    float metal = Sine(880f, t) + 0.6f * Sine(2420f, t) + 0.3f * Sine(4750f, t); // nada tak harmonis = bunyi logam
                    float env = t < 1.6f ? Mathf.Min(1f, t / 0.02f) : Mathf.Exp(-(t - 1.6f) / 0.15f);
                    return 0.22f * hammer * metal * env;
                }) },
                [SoundId.Door] = new[] { Clip("Pintu", 0.65f, t => 0.12f * Sine(210f + 30f * Mathf.Sin(t * 23f), t) * Env(t, 0.05f, 0.18f) * (t < 0.45f ? 1f : 0f)
                                                                 + 0.7f * Sine(70f, t) * Env(t - 0.45f, 0.003f, 0.06f)) },
            };

            // Langkah kaki: noise yang diredam (low-pass) + dentum rendah, tiga variasi agar tidak monoton.
            var steps = new AudioClip[3];
            for (int v = 0; v < steps.Length; v++)
            {
                float lp = 0f, alpha = 0.05f + v * 0.015f, thump = 70f + v * 9f;
                steps[v] = Clip("Langkah " + (v + 1), 0.16f, t =>
                {
                    lp += (Noise() - lp) * alpha;
                    return 1.8f * lp * Env(t, 0.004f, 0.035f) + 0.35f * Sine(thump, t) * Env(t, 0.002f, 0.03f);
                });
            }
            fx[SoundId.Footstep] = steps;
            return fx;
        }

        /// <summary>Dengung ruangan pelan (AC + listrik), bisa diulang tanpa sambungan terdengar.</summary>
        public static AudioClip RoomTone()
        {
            const float seconds = 6f, overlap = 0.5f;
            int n = (int)(seconds * Rate), fade = (int)(overlap * Rate);
            var raw = new float[n + fade];
            float brown = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + Noise() * 0.02f, -1f, 1f) * 0.998f;
                raw[i] = 0.5f * brown + 0.02f * Sine(100f, t) + 0.01f * Sine(200f, t);
            }
            var data = new float[n];
            for (int i = 0; i < n; i++)
                data[i] = i < fade ? Mathf.Lerp(raw[n + i], raw[i], i / (float)fade) : raw[i]; // ekor dicampur ke awal = loop mulus
            var clip = AudioClip.Create("Suasana Ruangan", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Musik latar tenang 90 BPM, 8 birama Am–F–C–G (±21 detik, diulang): pad lembut, arpeggio petik, bas, dan hi-hat halus.
        /// </summary>
        public static AudioClip Music()
        {
            const int rate = 22050;
            const float beat = 60f / 90f, bar = beat * 4f, eighth = beat / 2f;
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 } };
            int[] bass = { 45, 41, 48, 43 };
            int[] arpOrder = { 0, 1, 2, 1 };
            return Clip("Musik Latar", bar * 8f, t =>
            {
                int barIndex = (int)(t / bar);
                var chord = chords[barIndex % 4];
                float tb = t - barIndex * bar;

                float padEnv = Mathf.Min(1f, tb / 0.35f, (bar - tb) / 0.35f);
                float pad = 0f;
                foreach (int note in chord)
                {
                    float hz = Midi(note);
                    pad += Sine(hz, t) + 0.5f * Sine(hz * 1.003f, t); // dua osilator sedikit sumbang = lebar dan hangat
                }

                int step = (int)(t / eighth);
                float te = t - step * eighth;
                float arp = Bell(Midi(chord[arpOrder[step % 4]] + 12), te, 0.16f);

                int beatIndex = (int)(tb / beat);
                float tbeat = tb - beatIndex * beat;
                float low = beatIndex % 2 == 0 ? Sine(Midi(bass[barIndex % 4]), t) * Env(tbeat, 0.01f, 0.45f) : 0f;
                float hat = step % 2 == 1 ? Noise() * Env(te, 0.001f, 0.012f) : 0f;

                return 0.045f * pad * padEnv + 0.11f * arp + 0.22f * low + 0.025f * hat;
            }, rate);
        }
    }
}
