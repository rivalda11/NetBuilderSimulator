using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>LED anak objek ini berkedip acak seperti lampu aktivitas di rak server.</summary>
    public class LedBlink : MonoBehaviour
    {
        Renderer[] leds;
        float[] next;

        void Awake()
        {
            leds = GetComponentsInChildren<Renderer>();
            next = new float[leds.Length];
        }

        void Update()
        {
            for (int i = 0; i < leds.Length; i++)
            {
                if (Time.time < next[i]) continue;
                leds[i].enabled = Random.value > 0.35f;
                next[i] = Time.time + Random.Range(0.05f, 0.5f);
            }
        }
    }
}
