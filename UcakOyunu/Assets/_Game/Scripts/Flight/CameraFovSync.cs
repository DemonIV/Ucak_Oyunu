using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Kokpit katmanını çizen üst (overlay) kamera, ana kameranın görüş açısını çizimden hemen önce kopyalar:
    /// HUD'daki ufuk çizgisi dışarıdaki ufka otursun (Cinemachine açıyı her karede değiştirir).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFovSync : MonoBehaviour
    {
        [SerializeField] private Camera source;

        private Camera _camera;

        private void Awake() => _camera = GetComponent<Camera>();

        private void OnEnable() => RenderPipelineManager.beginContextRendering += Sync;

        private void OnDisable() => RenderPipelineManager.beginContextRendering -= Sync;

        private void Sync(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (source != null && _camera != null) _camera.fieldOfView = source.fieldOfView;
        }
    }
}
