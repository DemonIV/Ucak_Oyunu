using System;
using System.Collections.Generic;
using TMPro;
using UcakOyunu.Modes;
using UnityEngine;

namespace UcakOyunu.UI
{
    /// <summary>Yarışa özel HUD: büyük sıra göstergesi, canlı sıralama listesi ve rakiplerin üstünde isim etiketleri.</summary>
    public sealed class RaceHud : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text positionText;
        [SerializeField] private TMP_Text standingsText;
        [Tooltip("Etiketlerin konumlandığı tam ekran alan")]
        [SerializeField] private RectTransform tagRoot;
        [SerializeField] private RectTransform[] tags = Array.Empty<RectTransform>();
        [SerializeField] private Color leaderColor = new Color(1f, 0.82f, 0.3f);
        [Tooltip("Etiket, uçağın bu kadar üstünde (m)")]
        [SerializeField] private float tagHeight = 5f;
        [SerializeField] private float tagMinDistance = 18f;
        [SerializeField] private float tagMaxDistance = 900f;

        private IReadOnlyList<RaceRival> _rivals = Array.Empty<RaceRival>();
        private Transform _player;
        private Camera _camera;
        private int _lastPosition = -1;

        private void Awake()
        {
            foreach (var tag in tags) tag.gameObject.SetActive(false);
        }

        public void SetRivals(IReadOnlyList<RaceRival> rivals, Transform player)
        {
            _rivals = rivals;
            _player = player;
            for (int i = 0; i < tags.Length && i < rivals.Count; i++)
            {
                var label = tags[i].GetComponentInChildren<TMP_Text>(true);
                label.text = rivals[i].PilotName;
                label.color = rivals[i].Color;
            }
        }

        public void SetPosition(int position, int total)
        {
            if (position == _lastPosition) return;
            _lastPosition = position;
            positionText.text = $"{position}<size=50%>/{total}</size>";
            positionText.color = position == 1 ? leaderColor : Color.white;
        }

        public void SetStandings(string text) => standingsText.text = text;

        public void Hide()
        {
            root.SetActive(false);
            tagRoot.gameObject.SetActive(false);
            enabled = false;
        }

        private void LateUpdate()
        {
            if (_player == null) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            for (int i = 0; i < tags.Length && i < _rivals.Count; i++)
            {
                Vector3 world = _rivals[i].transform.position;
                float distance = Vector3.Distance(_player.position, world);
                Vector3 screen = _camera.WorldToScreenPoint(world + Vector3.up * tagHeight);
                bool show = screen.z > 0f && distance > tagMinDistance && distance < tagMaxDistance;

                var tag = tags[i];
                if (tag.gameObject.activeSelf != show) tag.gameObject.SetActive(show);
                if (show && RectTransformUtility.ScreenPointToLocalPointInRectangle(tagRoot, screen, null, out var local))
                    tag.anchoredPosition = local;
            }
        }
    }
}
