using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>Deniz yüzeyi: dalga (normal) dokusunu ağır ağır kaydırır. Oyunda malzemenin kopyasıyla çalışır, asset değişmez.</summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class WaterSurface : MonoBehaviour
    {
        [Tooltip("Doku kayma hızı (UV/sn)")]
        [SerializeField] private Vector2 speed = new Vector2(0.0035f, 0.0022f);

        private Material _material;
        private Vector2 _offset;

        private void Start()
        {
            if (!Application.isPlaying) return;
            _material = GetComponent<Renderer>().material;
            _offset = _material.mainTextureOffset;
        }

        private void Update()
        {
            if (_material == null) return;
            _offset += speed * Time.deltaTime;
            _offset.x %= 1f;
            _offset.y %= 1f;
            _material.mainTextureOffset = _offset;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
