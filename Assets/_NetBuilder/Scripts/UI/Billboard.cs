using UnityEngine;

namespace NetBuilder.UI
{
    /// <summary>Label dunia yang selalu menghadap kamera.</summary>
    public class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }
}
