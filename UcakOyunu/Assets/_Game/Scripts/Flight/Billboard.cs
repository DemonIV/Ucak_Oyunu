using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>Düz parlama dörtgenini her karede kameraya çevirir (füze motoru gibi küçük ışık noktaları için).</summary>
    public sealed class Billboard : MonoBehaviour
    {
        private Camera _camera;

        private void LateUpdate()
        {
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if (_camera == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - _camera.transform.position, _camera.transform.up);
        }
    }
}