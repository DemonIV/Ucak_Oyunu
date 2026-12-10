using System;
using UnityEngine;

namespace UcakOyunu.Combat
{
    public enum CombatTeam
    {
        Player,
        Enemy
    }

    /// <summary>Can puanı. Saf C# → birim testine uygun.</summary>
    public sealed class Health
    {
        public float Max { get; }
        public float Current { get; private set; }
        public float Fraction => Current / Max;
        public bool IsDead => Current <= 0f;

        /// <summary>Can sıfıra indiğinde, her hayat için bir kez.</summary>
        public event Action Died;

        public Health(float max)
        {
            Max = Mathf.Max(1f, max);
            Current = Max;
        }

        public void Damage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            if (IsDead) Died?.Invoke();
        }

        /// <summary>Canı, azami canın verilen oranı kadar onarır (ölüyü diriltmez).</summary>
        public void Repair(float fraction)
        {
            if (!IsDead) Current = Mathf.Min(Max, Current + Max * Mathf.Max(0f, fraction));
        }

        /// <summary>Reklamla devam: canı verilen orana getirir.</summary>
        public void Revive(float fraction) => Current = Max * Mathf.Clamp(fraction, 0.01f, 1f);
    }
}
