using System;
using System.Collections.Generic;
using TMPro;
using UcakOyunu.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Dogfight HUD'u: can, nişangâh, nişan noktası, düşman işaretleri, füze düğmesi, isabet/hasar geri bildirimi.</summary>
    public sealed class DogfightHud : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [Tooltip("İşaretlerin konumlandığı tam ekran alan")]
        [SerializeField] private RectTransform overlay;
        [SerializeField] private RectTransform crosshair;
        [SerializeField] private Image crosshairImage;
        [SerializeField] private RectTransform leadMarker;
        [SerializeField] private EnemyMarker[] markers = Array.Empty<EnemyMarker>();

        [Header("Can")]
        [SerializeField] private Image healthFill;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private Image damageFlash;
        [SerializeField] private Color healthyColor = new Color(0.4f, 0.9f, 0.45f);
        [SerializeField] private Color criticalColor = new Color(1f, 0.25f, 0.2f);

        [Header("Füze")]
        [SerializeField] private Image missileImage;
        [SerializeField] private Image missileReload;
        [SerializeField] private TMP_Text missileLabel;
        [SerializeField] private TMP_Text lockText;
        [SerializeField] private Color missileReady = new Color(0.9f, 0.2f, 0.15f, 0.95f);
        [SerializeField] private Color missileIdle = new Color(0.45f, 0.3f, 0.3f, 0.6f);

        private const float CrosshairDistance = 320f;
        private const float HitFlash = 0.12f;

        private CombatUnit _player;
        private PlayerWeapons _weapons;
        private IReadOnlyList<CombatUnit> _enemies = Array.Empty<CombatUnit>();
        private Canvas _canvas;
        private Camera _camera;
        private float _hitFlash;
        private float _damage;
        private int _lastMissiles = -1;
        private int _lastHealth = -1;

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();
            SetFlash(0f);
            HideOverlay();
        }

        public void Bind(CombatUnit player, PlayerWeapons weapons, IReadOnlyList<CombatUnit> enemies)
        {
            _player = player;
            _weapons = weapons;
            _enemies = enemies;
        }

        /// <summary>Oyuncu isabet kaydetti: nişangâh yanıp söner.</summary>
        public void FlashHit() => _hitFlash = HitFlash;

        /// <summary>Oyuncu vuruldu: ekran kızarır.</summary>
        public void FlashDamage(float healthFraction) => _damage = Mathf.Clamp01(_damage + 0.2f + healthFraction * 2f);

        public void Hide()
        {
            root.SetActive(false);
            HideOverlay();
            SetFlash(0f);
            enabled = false;
        }

        private void LateUpdate()
        {
            if (_player == null) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            UpdateHealth();
            if (!_player.IsAlive)
            {
                HideOverlay();
                return;
            }

            float scale = _canvas != null ? _canvas.scaleFactor : 1f;
            UpdateCrosshair();
            UpdateMarkers(scale);
            UpdateMissile();
        }

        private void UpdateHealth()
        {
            float fraction = _player.Health.Fraction;
            healthFill.fillAmount = fraction;
            healthFill.color = Color.Lerp(criticalColor, healthyColor, Mathf.InverseLerp(0.2f, 0.65f, fraction));
            int percent = Mathf.CeilToInt(fraction * 100f);
            if (percent != _lastHealth)
            {
                _lastHealth = percent;
                healthText.SetText("CAN %{0}", percent);
            }

            _damage = Mathf.MoveTowards(_damage, 0f, Time.deltaTime * 1.8f);
            SetFlash(_damage * 0.45f);
        }

        private void UpdateCrosshair()
        {
            PlaceAt(crosshair, _player.Position + _player.Forward * CrosshairDistance);
            _hitFlash -= Time.deltaTime;
            crosshairImage.color = _hitFlash > 0f ? Color.white
                : _weapons.OnTarget ? new Color(1f, 0.3f, 0.2f, 1f)
                : new Color(0.6f, 1f, 0.7f, 0.85f);
            crosshair.localScale = Vector3.one * (_hitFlash > 0f ? 1.25f : 1f);

            if (_weapons.InRange) PlaceAt(leadMarker, _weapons.LeadPoint);
            else ScreenMarker.SetVisible(leadMarker, false);
        }

        private void PlaceAt(RectTransform element, Vector3 world)
        {
            Vector3 screen = _camera.WorldToScreenPoint(world);
            ScreenMarker.SetVisible(element, screen.z > 0f);
            if (screen.z > 0f) ScreenMarker.Place(overlay, element, screen);
        }

        private void UpdateMarkers(float scale)
        {
            for (int i = 0; i < markers.Length; i++)
            {
                if (i >= _enemies.Count || !_enemies[i].IsAlive)
                {
                    markers[i].Hide();
                    continue;
                }
                var enemy = _enemies[i];
                float lock01 = _weapons.Lock.Target == enemy ? _weapons.Lock.Progress : 0f;
                markers[i].Show(_camera, overlay, scale, enemy, Vector3.Distance(_player.Position, enemy.Position),
                    _weapons.Target == enemy, lock01);
            }
        }

        private void UpdateMissile()
        {
            bool ready = _weapons.Missiles > 0 && _weapons.Lock.IsLocked;
            missileImage.color = ready ? missileReady : missileIdle;
            missileReload.fillAmount = _weapons.Reload01;
            ScreenMarker.SetVisible(lockText, ready);
            if (_weapons.Missiles != _lastMissiles)
            {
                _lastMissiles = _weapons.Missiles;
                missileLabel.SetText("FÜZE\n{0}", _lastMissiles);
            }
        }

        private void HideOverlay()
        {
            ScreenMarker.SetVisible(crosshair, false);
            ScreenMarker.SetVisible(leadMarker, false);
            ScreenMarker.SetVisible(lockText, false);
            foreach (var marker in markers) marker.Hide();
        }

        private void SetFlash(float alpha)
        {
            var color = damageFlash.color;
            color.a = alpha;
            damageFlash.color = color;
            damageFlash.enabled = alpha > 0.01f;
        }
    }
}
