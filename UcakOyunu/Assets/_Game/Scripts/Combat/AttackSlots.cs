using System.Collections.Generic;

namespace UcakOyunu.Combat
{
    /// <summary>
    /// Aynı anda saldırabilecek düşman sayısını sınırlar; diğerleri çevrede dolanır.
    /// Böylece kalabalık dalgalar adil kalır.
    /// </summary>
    public sealed class AttackSlots
    {
        private readonly HashSet<object> _holders = new HashSet<object>();
        private readonly int _max;

        public AttackSlots(int max) => _max = max < 1 ? 1 : max;

        public int Used => _holders.Count;

        public bool TryTake(object holder) =>
            _holders.Contains(holder) || (_holders.Count < _max && _holders.Add(holder));

        public void Release(object holder) => _holders.Remove(holder);
    }
}
