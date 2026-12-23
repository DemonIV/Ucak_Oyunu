using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>Sabit hızla döner (deniz feneri huzmesi).</summary>
    public sealed class Rotator : MonoBehaviour
    {
        [SerializeField] private Vector3 degreesPerSecond = new Vector3(0f, 36f, 0f);

        private void Update() => transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
