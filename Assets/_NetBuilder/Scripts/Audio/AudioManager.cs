using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace NetBuilder.Audio
{
    // Nilai baru selalu ditambah di akhir: angka enum tersimpan di scene.
    public enum SoundId { Footstep, Switch, Pickup, Place, CablePlug, Reject, PingOk, PingFail, Fault, LevelComplete, UiClick, Door, Hover, ClockTick, TimeWarning, TimeUp }

    /// <summary>
    /// Satu titik untuk semua suara: efek, dengung ruangan, dan musik latar.
    /// Klip dari Inspector didahulukan; slot kosong memakai suara sintesis (SoundSynth).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public SoundId id;
            [Tooltip("Lebih dari satu klip = dipilih acak (misalnya variasi langkah kaki).")]
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] Entry[] sounds;
        [SerializeField] AudioClip ambient;
        [SerializeField, Range(0f, 1f)] float ambientVolume = 0.25f;
        [Tooltip("Musik menu utama (kosong = musik sintesis).")]
        [SerializeField] AudioClip music;
        [Tooltip("Musik saat bermain (kosong = musik menu).")]
        [SerializeField] AudioClip labMusic;
        [Tooltip("Musik tegang di menit terakhir batas waktu lab (kosong = musik bermain).")]
        [SerializeField] AudioClip hurryMusic;
        [SerializeField, Range(0f, 1f)] float menuMusicVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] float gameMusicVolume = 0.14f;

        static AudioManager instance;
        AudioSource sfx, musicSource;
        Dictionary<SoundId, AudioClip[]> synth;
        AudioClip menuClip, labClip, hurryClip;
        bool inMenu = true, hurry;
        float musicTarget;

        void Awake()
        {
            instance = this;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            synth = SoundSynth.Effects();

            Loop(ambient != null ? ambient : SoundSynth.RoomTone(), ambientVolume);
            musicTarget = menuMusicVolume;
            menuClip = music != null ? music : SoundSynth.Music();
            labClip = labMusic != null ? labMusic : menuClip;
            hurryClip = hurryMusic != null ? hurryMusic : labClip;
            musicSource = Loop(menuClip, 0f); // naik pelan di Update
        }

        AudioClip WantedMusic => inMenu ? menuClip : hurry ? hurryClip : labClip;

        AudioSource Loop(AudioClip clip, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.Play();
            return source;
        }

        void Update()
        {
            // Ganti lagu: pudar keluar cepat, tukar klip, lalu naik pelan ke volume target.
            if (musicSource.clip != WantedMusic)
            {
                musicSource.volume = Mathf.MoveTowards(musicSource.volume, 0f, Time.unscaledDeltaTime * 1.5f);
                if (musicSource.volume > 0.001f) return;
                musicSource.clip = WantedMusic;
                musicSource.Play();
            }
            // Saat Pak Arif berbicara musik turun ke 25% dengan cepat, lalu naik pelan setelah ia selesai.
            float target = musicTarget * (duck ? 0.25f : 1f);
            float speed = musicSource.volume > target ? 1.5f : 0.4f;
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, target, Time.unscaledDeltaTime * speed);
        }

        bool duck;

        /// <summary>Pelankan musik selama ada suara orang berbicara.</summary>
        public static void Duck(bool on)
        {
            if (instance != null) instance.duck = on;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Musik lebih keras di menu, pelan saat bermain agar tidak mengganggu konsentrasi.</summary>
        public static void SetMenuMusic(bool menu)
        {
            if (instance == null) return;
            instance.inMenu = menu;
            instance.musicTarget = menu ? instance.menuMusicVolume : instance.gameMusicVolume;
        }

        /// <summary>Musik tegang selama menit terakhir batas waktu lab.</summary>
        public static void SetHurry(bool on)
        {
            if (instance != null) instance.hurry = on;
        }

        public static void Play(SoundId id, float volumeScale = 1f)
        {
            if (instance == null) return;
            AudioClip[] clips = null;
            float volume = 1f;
            foreach (var e in instance.sounds)
            {
                if (e.id != id || e.clips == null || e.clips.Length == 0) continue;
                clips = e.clips;
                volume = e.volume;
                break;
            }
            if (clips == null && !instance.synth.TryGetValue(id, out clips)) return;
            var clip = clips[Random.Range(0, clips.Length)];
            if (clip != null) instance.sfx.PlayOneShot(clip, volume * volumeScale);
        }
    }
}
