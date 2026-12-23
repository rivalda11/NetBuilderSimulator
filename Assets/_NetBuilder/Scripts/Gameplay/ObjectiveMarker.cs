using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Penanda kuning yang melayang dan berputar di atas tujuan langkah berikutnya.</summary>
    public class ObjectiveMarker : MonoBehaviour
    {
        Vector3 target;

        public void Point(Vector3? position)
        {
            gameObject.SetActive(position.HasValue);
            if (position.HasValue) target = position.Value;
        }

        void Update()
        {
            transform.position = target + Vector3.up * (Mathf.Sin(Time.time * 3f) * 0.06f);
            transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
        }
    }
}
