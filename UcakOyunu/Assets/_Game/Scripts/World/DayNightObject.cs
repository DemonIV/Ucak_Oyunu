using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>Yalnız gündüz ya da yalnız gece görünen nesne (fener huzmesi, kutup ışıkları). <see cref="MapEnvironment"/> açar/kapatır.</summary>
    public sealed class DayNightObject : MonoBehaviour
    {
        public enum Visibility { DayOnly, NightOnly }

        [SerializeField] private Visibility visibility = Visibility.NightOnly;

        public Visibility Mode => visibility;

        public void Apply(bool night) => gameObject.SetActive(visibility == Visibility.NightOnly ? night : !night);
    }
}
