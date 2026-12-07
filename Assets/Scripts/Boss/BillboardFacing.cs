using UnityEngine;

namespace Arcadium
{
    /// <summary>Yaw-only billboard so the boss sprite always faces the gameplay camera.</summary>
    public class BillboardFacing : MonoBehaviour
    {
        public Camera targetCamera;
        public bool yawOnly = true;

        void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
            }

            Vector3 toCam = targetCamera.transform.position - transform.position;
            if (yawOnly) toCam.y = 0f;
            if (toCam.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        }
    }
}
