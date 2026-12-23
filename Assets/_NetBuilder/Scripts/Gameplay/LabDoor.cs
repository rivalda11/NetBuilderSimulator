using NetBuilder.Audio;
using NetBuilder.Data;
using NetBuilder.Game;
using NetBuilder.UI;
using TMPro;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>
    /// Pintu lab di lorong. Terbuka sendiri saat pemain mendekat jika lab sudah terbuka;
    /// jika masih terkunci, pemain diberi tahu lab mana yang harus diselesaikan dulu.
    /// </summary>
    public class LabDoor : MonoBehaviour
    {
        const float OpenDistance = 2.2f;
        const float OpenAngle = 100f;

        [SerializeField] LevelDefinition level;
        [SerializeField] HUD hud;
        [SerializeField] Transform hinge;
        [SerializeField] Renderer lamp;
        [SerializeField] Material lockedLamp;
        [SerializeField] Material unlockedLamp;
        [SerializeField] TMP_Text sign;

        Transform player;
        float angle;
        bool open, warned, caseShown;

        public int Number => level.number;
        /// <summary>Tengah pintu di sisi lorong (papan nama tepat di atasnya).</summary>
        public Vector3 SignPosition => sign.transform.position;
        int shownStars = -1;

        void Start() => player = GameObject.FindWithTag("Player").transform;

        /// <summary>Papan nama pintu; baris bintang muncul setelah lab selesai dan ikut naik saat rekor bertambah.</summary>
        void UpdateSign()
        {
            int stars = GameProgress.Stars(level.number);
            if (stars == shownStars) return;
            shownStars = stars;
            sign.text = (string.IsNullOrEmpty(level.room)
                            ? $"LAB {level.number}\n<size=55%>{level.heading}</size>"
                            : $"{level.room}\n<size=50%>RUANG {level.number} · {level.heading}</size>")
                        + (stars > 0 ? $"\n<size=60%>{StarText.Row(stars)}</size>" : "");
        }

        void Update()
        {
            UpdateSign();
            bool unlocked = GameProgress.IsUnlocked(level.number);
            lamp.sharedMaterial = unlocked ? unlockedLamp : lockedLamp;

            var offset = player.position - transform.position;
            offset.y = 0f;
            bool near = offset.magnitude < OpenDistance;

            if (!near) warned = false; // kartu kasus cukup sekali per sesi: rak gudang dekat pintu membuat "near" sering berganti
            else if (unlocked && !caseShown && !GameProgress.IsCompleted(level.number))
            {
                caseShown = true;
                hud.ShowCase(string.IsNullOrEmpty(level.room) ? $"LAB {level.number}" : level.room,
                    StoryText.Cases[(level.number - 1) % StoryText.Cases.Length]);
            }
            else if (!unlocked && !warned)
            {
                warned = true;
                AudioManager.Play(SoundId.Reject);
                hud.Toast($"Lab {level.number} masih terkunci. Selesaikan Lab {level.number - 1} terlebih dahulu.", 3f);
            }

            bool shouldOpen = near && unlocked;
            if (shouldOpen && !open) AudioManager.Play(SoundId.Door);
            open = shouldOpen;
            angle = Mathf.MoveTowards(angle, open ? OpenAngle : 0f, 220f * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }
    }
}
