using System;
using System.Collections.Generic;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UnityEngine;

namespace UcakOyunu.Modes
{
    [Serializable]
    public struct DogfightEnemySpec
    {
        public AircraftData aircraft;
        [Min(1)] public int count;
        [Tooltip("Pilot becerisi (0..1): tepki, dönüş sertliği, atış sıklığı")]
        [Range(0f, 1f)] public float skill;
    }

    [Serializable]
    public sealed class DogfightWave
    {
        public List<DogfightEnemySpec> enemies = new List<DogfightEnemySpec>();

        public int Count
        {
            get
            {
                int total = 0;
                foreach (var e in enemies) total += e.count;
                return total;
            }
        }
    }

    /// <summary>Dogfight görevi: sırayla gelen düşman dalgaları. Tüm görevler aynı sahnede oynanır.</summary>
    [CreateAssetMenu(fileName = "Dogfight_", menuName = "UcakOyunu/Dogfight Data", order = 5)]
    public sealed class DogfightData : CourseData
    {
        [Header("Dogfight")]
        public List<DogfightWave> waves = new List<DogfightWave>();
        [Tooltip("Düşman canı = uçağının canı × bu")]
        [Range(0.1f, 2f)] public float enemyHealthScale = 0.6f;
        [Tooltip("Düşman mermi hasarı = uçağının hasarı × bu")]
        [Range(0.05f, 2f)] public float enemyDamageScale = 0.4f;
        [Tooltip("Aynı anda en çok kaç düşman saldırır (diğerleri dolanır)")]
        [Min(1)] public int maxAttackers = 2;
        public Vector3 arenaCenter = new Vector3(0f, 260f, 0f);
        [Tooltip("Merkezden bu kadar (m) uzaklaşınca 'savaş alanına dön' uyarısı")]
        [Min(300f)] public float arenaRadius = 1500f;
        [Tooltip("Bu irtifanın (m) üstünde de aynı uyarı")]
        public float ceiling = 800f;

        public override GameModeType Mode => GameModeType.Dogfight;
        public override bool IsPlayable => EnemyCount > 0;

        public int EnemyCount
        {
            get
            {
                int total = 0;
                foreach (var wave in waves) total += wave.Count;
                return total;
            }
        }
    }
}
