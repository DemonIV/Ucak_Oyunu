using System;
using System.Collections.Generic;
using UcakOyunu.Meta;
using UcakOyunu.World;
using UnityEngine;

namespace UcakOyunu.Modes
{
    [Serializable]
    public struct GatePose
    {
        public Vector3 position;
        /// <summary>Halkanın içinden geçiş yönü (normalize).</summary>
        public Vector3 forward;
        [Min(4f)] public float radius;

        public GatePose(Vector3 position, Vector3 forward, float radius)
        {
            this.position = position;
            this.forward = forward.normalized;
            this.radius = radius;
        }

        public Quaternion Rotation => Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.forward, Vector3.up);
    }

    /// <summary>
    /// Arcade halka parkuru. Tek bir Arcade sahnesi, bu veriden halkaları dizer → yeni bölüm = yeni asset.
    /// Yarışlar (<see cref="RaceData"/>), Dogfight (<see cref="DogfightData"/>) ve Serbest Uçuş görevleri
    /// (<see cref="FreeFlightData"/>) bundan türer.
    /// </summary>
    [CreateAssetMenu(fileName = "Course_", menuName = "UcakOyunu/Course Data", order = 3)]
    public class CourseData : ScriptableObject
    {
        [Tooltip("Kayıt dosyasında kullanılan sabit kimlik. Yayından sonra DEĞİŞTİRME.")]
        public string id;
        public string displayName;
        [TextArea(1, 3)] public string description;
        public int order;
        [Tooltip("Eğitim parkuru: düşünce ücretsiz devam, ipuçları, özel ödül")]
        public bool isTutorial;
        [Tooltip("Bölümün oynandığı harita (boşsa GameConfig'teki ilk harita)")]
        public MapData map;

        [Header("Başlangıç")]
        public Vector3 spawnPosition = new Vector3(0f, 120f, -250f);
        public Vector3 spawnForward = Vector3.forward;

        [Header("Halkalar (sırayla)")]
        public List<GatePose> gates = new List<GatePose>();

        [Header("Yıldız süreleri (sn)")]
        [Tooltip("Tüm halkalar + bu süre veya altı = 3 yıldız")]
        [Min(1f)] public float threeStarTime = 40f;
        [Tooltip("Halkaların %90'ı + bu süre veya altı = en az 2 yıldız")]
        [Min(1f)] public float twoStarTime = 55f;

        public virtual GameModeType Mode => GameModeType.Arcade;
        public int GateCount => gates?.Count ?? 0;
        /// <summary>Oynanacak içerik var mı.</summary>
        public virtual bool IsPlayable => GateCount > 0;
        /// <summary>Süre tutulur ve en iyisi kaydedilir.</summary>
        public virtual bool IsTimed => true;
        public Quaternion SpawnRotation => Quaternion.LookRotation(spawnForward.sqrMagnitude > 1e-6f ? spawnForward : Vector3.forward, Vector3.up);

        /// <summary>Başlangıçtan son halkaya kadar düz çizgi uzunluğu (m).</summary>
        public float PathLength()
        {
            float length = 0f;
            Vector3 previous = spawnPosition;
            if (gates == null) return 0f;
            foreach (var gate in gates)
            {
                length += Vector3.Distance(previous, gate.position);
                previous = gate.position;
            }
            return length;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name.Replace("Course_", string.Empty).ToLowerInvariant();
            if (twoStarTime < threeStarTime) twoStarTime = threeStarTime;
        }
    }
}
