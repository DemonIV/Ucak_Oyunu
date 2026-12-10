using System;
using System.Collections.Generic;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Kontrol noktalarından geçen kapalı Catmull-Rom eğrisi, yol uzunluğuna göre parametreli.
    /// 0 = ilk nokta (başlangıç/bitiş çizgisi); negatif ve <see cref="Length"/>'ten büyük değerler turu sarar.
    /// </summary>
    public sealed class RaceTrackPath
    {
        private const int SamplesPerSegment = 32;
        private const float TangentStep = 4f;
        private const float CurvatureStep = 25f;

        private readonly Vector3[] _samples;
        private readonly float[] _distances; // _samples ile aynı sırada birikimli uzunluk; son eleman = Length

        public int PointCount { get; }
        public float Length { get; }

        public RaceTrackPath(IReadOnlyList<Vector3> points)
        {
            if (points == null || points.Count < 3)
                throw new ArgumentException("Kapalı bir yarış turu en az 3 nokta ister.", nameof(points));

            PointCount = points.Count;
            int count = PointCount * SamplesPerSegment;
            _samples = new Vector3[count + 1];
            _distances = new float[count + 1];

            for (int i = 0; i < count; i++)
            {
                int segment = i / SamplesPerSegment;
                float t = (i % SamplesPerSegment) / (float)SamplesPerSegment;
                _samples[i] = CatmullRom(
                    points[(segment - 1 + PointCount) % PointCount],
                    points[segment],
                    points[(segment + 1) % PointCount],
                    points[(segment + 2) % PointCount], t);
            }
            _samples[count] = _samples[0];

            for (int i = 1; i <= count; i++)
                _distances[i] = _distances[i - 1] + Vector3.Distance(_samples[i - 1], _samples[i]);
            Length = _distances[count];
        }

        /// <summary>index numaralı kontrol noktasının tur içindeki uzaklığı (m).</summary>
        public float PointDistance(int index) => _distances[index * SamplesPerSegment];

        /// <summary>
        /// Yarış boyunca sırayla geçilen kontrol noktasının toplam uzaklığı
        /// (0 = başlangıç çizgisi, PointCount = ilk turun sonu, ...).
        /// </summary>
        public float CheckpointDistance(int checkpoint) =>
            checkpoint / PointCount * Length + PointDistance(checkpoint % PointCount);

        public Vector3 Position(float distance)
        {
            distance = Mathf.Repeat(distance, Length);
            int index = Array.BinarySearch(_distances, distance);
            if (index < 0) index = ~index; // distance'tan büyük ilk örnek
            index = Mathf.Clamp(index, 1, _distances.Length - 1);

            float start = _distances[index - 1];
            float span = _distances[index] - start;
            float t = span > 1e-5f ? (distance - start) / span : 0f;
            return Vector3.Lerp(_samples[index - 1], _samples[index], t);
        }

        public Vector3 Tangent(float distance) =>
            (Position(distance + TangentStep) - Position(distance - TangentStep)).normalized;

        /// <summary>Noktanın, rotanın [from, to] bölümüne en kısa uzaklığı (yaklaşık, 25 m adımla).</summary>
        public float DistanceTo(Vector3 point, float from, float to)
        {
            float best = float.MaxValue;
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / 25f));
            for (int i = 0; i <= steps; i++)
                best = Mathf.Min(best, (Position(Mathf.Lerp(from, to, i / (float)steps)) - point).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        /// <summary>Yatay düzlemde eğrilik (radyan/m). Sağa dönüş +, sola dönüş -.</summary>
        public float Curvature(float distance)
        {
            Vector3 before = Tangent(distance - CurvatureStep);
            Vector3 after = Tangent(distance + CurvatureStep);
            before.y = after.y = 0f;
            return Vector3.SignedAngle(before, after, Vector3.up) * Mathf.Deg2Rad / (2f * CurvatureStep);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}
