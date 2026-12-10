using UcakOyunu.Data;
using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>Uçulabilir uçak rig'i kurar: Rigidbody + çarpıştırıcı + görsel model + AircraftController.</summary>
    public static class AircraftFactory
    {
        public static AircraftController Create(AircraftData data, GameObject model, AircraftStats stats,
            FlightTuning tuning, IFlightInput input, Vector3 position, Quaternion rotation, int layer = 0)
        {
            var root = new GameObject($"Aircraft_{data.id}");
            root.transform.SetPositionAndRotation(position, rotation);
            root.layer = layer;

            var body = root.AddComponent<Rigidbody>();
            body.mass = 1000f;

            var collider = root.AddComponent<CapsuleCollider>();
            collider.direction = 2; // Z ekseni
            collider.radius = 1.2f;
            collider.height = 9f;

            if (model != null) CreateVisual(model, root.transform);

            var controller = root.AddComponent<AircraftController>();
            controller.Initialize(data, stats, tuning, input);
            return controller;
        }

        /// <summary>Modeli verilen ebeveynin altına, çarpıştırıcıları ve fizikleri temizlenmiş olarak yerleştirir.</summary>
        public static GameObject CreateVisual(GameObject model, Transform parent)
        {
            var instance = Object.Instantiate(model, parent);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            foreach (var c in instance.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var rb in instance.GetComponentsInChildren<Rigidbody>()) Object.Destroy(rb);
            return instance;
        }
    }
}
