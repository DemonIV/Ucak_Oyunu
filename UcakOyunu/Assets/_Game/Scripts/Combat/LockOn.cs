using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>Kilitlenme sayacı: aynı hedef nişan konisinde kaldıkça dolar, çıkınca hızla boşalır.</summary>
    public sealed class LockOn<T> where T : class
    {
        private readonly float _lockTime;
        private readonly float _loseTime;

        public T Target { get; private set; }
        /// <summary>0..1; 1 = kilitli.</summary>
        public float Progress { get; private set; }
        public bool IsLocked => Target != null && Progress >= 1f;

        public LockOn(float lockTime, float loseTime)
        {
            _lockTime = Mathf.Max(0.01f, lockTime);
            _loseTime = Mathf.Max(0.01f, loseTime);
        }

        /// <param name="candidate">Şu an konide olan hedef; yoksa null.</param>
        public void Tick(float dt, T candidate)
        {
            if (candidate != null && candidate != Target)
            {
                Target = candidate;
                Progress = 0f;
            }

            if (candidate != null)
            {
                Progress = Mathf.Min(1f, Progress + dt / _lockTime);
            }
            else
            {
                Progress = Mathf.Max(0f, Progress - dt / _loseTime);
                if (Progress <= 0f) Target = null;
            }
        }

        public void Reset()
        {
            Target = null;
            Progress = 0f;
        }
    }
}
