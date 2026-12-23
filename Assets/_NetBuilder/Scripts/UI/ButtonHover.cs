using NetBuilder.Audio;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NetBuilder.UI
{
    /// <summary>Tombol membesar halus + bunyi "tik" saat disorot mouse. Memakai waktu unscaled karena menu berjalan saat game dijeda.</summary>
    public class ButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const float HoverScale = 1.05f;
        float target = 1f;

        public void OnPointerEnter(PointerEventData _)
        {
            target = HoverScale;
            AudioManager.Play(SoundId.Hover);
        }

        public void OnPointerExit(PointerEventData _) => target = 1f;

        void OnDisable()
        {
            target = 1f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            float s = Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 0.8f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
