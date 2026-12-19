using System;
using System.Collections.Generic;
using UcakOyunu.Meta;
using UnityEngine;

namespace UcakOyunu.Modes
{
    public enum FlightTaskType
    {
        /// <summary>Balonların içinden geç (istediğin sırayla).</summary>
        Balloon,
        /// <summary>Yerin yakınından geçip fotoğrafla (istediğin sırayla).</summary>
        Photo,
        /// <summary>Hedefin üstünden alçaktan geç; yardım kutusu kendiliğinden bırakılır.</summary>
        Deliver,
        /// <summary>Bölümün halkalarından sırayla geç.</summary>
        Gates,
        /// <summary>Piste in (dur).</summary>
        Land
    }

    /// <summary>Serbest Uçuş görevinin bir adımı.</summary>
    [Serializable]
    public sealed class FlightTask
    {
        public FlightTaskType type;
        [Tooltip("Üstte görünen kısa hedef (\"Köye yardım bırak\")")]
        public string label;
        [TextArea(1, 3)] public string hint;
        [Tooltip("Balon / fotoğraf / teslimat noktaları")]
        public List<Vector3> points = new List<Vector3>();
        [Min(5f)] public float radius = 40f;
        [Tooltip("Teslimat: noktanın en çok bu kadar (m) üstünden geçilmeli")]
        [Min(10f)] public float maxHeight = 140f;
        [Tooltip("İniş: pist kimliği (boş = herhangi bir pist)")]
        public string runwayId;
        [Tooltip("Yön okunu gösterme: oyuncu hedefi gözüyle arar")]
        public bool hideDirection;

        public bool UsesPoints => type == FlightTaskType.Balloon || type == FlightTaskType.Photo || type == FlightTaskType.Deliver;

        public bool IsReached(Vector3 point, Vector3 position)
        {
            if (type != FlightTaskType.Deliver) return Vector3.Distance(point, position) <= radius;
            return IsAbove(point, position) && position.y - point.y <= maxHeight;
        }

        /// <summary>Teslimat: yatayda hedefin üstünde (irtifaya bakmadan).</summary>
        public bool IsAbove(Vector3 point, Vector3 position) =>
            new Vector2(position.x - point.x, position.z - point.z).magnitude <= radius;

        public bool AcceptsRunway(string id) => type == FlightTaskType.Land && (string.IsNullOrEmpty(runwayId) || runwayId == id);
    }

    /// <summary>Serbest Uçuş görevi: adımlar sırayla yapılır. Tüm görevler aynı ada sahnesinde oynanır.</summary>
    [CreateAssetMenu(fileName = "Flight_", menuName = "UcakOyunu/Free Flight Data", order = 6)]
    public sealed class FreeFlightData : CourseData
    {
        [Header("Serbest uçuş")]
        public List<FlightTask> tasks = new List<FlightTask>();
        [Tooltip("Bu pistten kalkarak başlar (boş = havada başlar)")]
        public string startRunwayId;
        [Tooltip("Süre sınırı (sn); 0 = sınırsız")]
        [Min(0f)] public float timeLimit;
        [Tooltip("Görevi bitirince verilen coin")]
        [Min(0)] public int rewardCoins = 100;
        [Tooltip("Gezinti: süre yok, balonlar isteğe bağlı, herhangi bir piste inince biter")]
        public bool freeRoam;

        public override GameModeType Mode => GameModeType.FreeFlight;
        public override bool IsPlayable => tasks.Count > 0;
        public override bool IsTimed => !freeRoam;

        public bool HasLanding
        {
            get
            {
                foreach (var task in tasks)
                    if (task.type == FlightTaskType.Land) return true;
                return false;
            }
        }

        /// <summary>Görevdeki toplam balon sayısı.</summary>
        public int BalloonCount
        {
            get
            {
                int total = 0;
                foreach (var task in tasks)
                    if (task.type == FlightTaskType.Balloon) total += task.points.Count;
                return total;
            }
        }

        public int GoalCount(FlightTask task) => task.type switch
        {
            FlightTaskType.Gates => GateCount,
            FlightTaskType.Land => 1,
            _ => task.points.Count
        };
    }
}
