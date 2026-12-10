using UcakOyunu.Data;
using UcakOyunu.Flight;
using UcakOyunu.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UcakOyunu.Core
{
    /// <summary>
    /// Uçuş test sahnesi: seçili uçağı doğurur, kamera ve HUD'u bağlar.
    /// Klavye: 1-8 uçak değiştir, R yeniden başlat, T joystick/tilt değiştir.
    /// </summary>
    public sealed class FlightTestBootstrap : MonoBehaviour
    {
        [SerializeField] private FlightTuning tuning;
        [SerializeField] private AircraftData[] aircraft = System.Array.Empty<AircraftData>();
        [SerializeField] private int selectedIndex;
        [Tooltip("Model prefabı olmayan uçaklar için yer tutucu görsel")]
        [SerializeField] private GameObject placeholderModel;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private PlayerFlightInput playerInput;
        [SerializeField] private FlightCameraEffects cameraEffects;
        [SerializeField] private FlightHud hud;
        [SerializeField] private float restartDelay = 2.5f;
        [Tooltip("Zeminin yarı genişliği (m); dışına çıkınca uçak başa döner")]
        [SerializeField] private float worldHalfSize = 2900f;

        private AircraftController _current;
        private float _crashTime = -1f;

        public AircraftController Current => _current;

        private void Start() => Spawn(selectedIndex);

        public void Spawn(int index)
        {
            if (aircraft.Length == 0 || tuning == null)
            {
                Debug.LogError("[FlightTestBootstrap] Uçak listesi veya FlightTuning eksik.", this);
                return;
            }

            selectedIndex = Mathf.Clamp(index, 0, aircraft.Length - 1);
            AircraftData data = aircraft[selectedIndex];

            if (_current != null)
            {
                _current.Crashed -= OnCrashed;
                Destroy(_current.gameObject);
            }

            Vector3 position = spawnPoint != null ? spawnPoint.position : new Vector3(0f, 120f, 0f);
            Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;

            _current = CreateAircraft(data, position, rotation);
            _current.Initialize(data, data.baseStats, tuning, playerInput);
            _current.AutoLevelAssist = GameSettings.AutoLevel;
            _current.Crashed += OnCrashed;
            _crashTime = -1f;

            if (cameraEffects != null) cameraEffects.SetTarget(_current);
            if (hud != null) hud.SetTarget(_current);

            Debug.Log($"[FlightTest] {data.displayName}: {data.baseStats}");
        }

        private AircraftController CreateAircraft(AircraftData data, Vector3 position, Quaternion rotation)
        {
            var root = new GameObject($"Aircraft_{data.id}");
            root.transform.SetPositionAndRotation(position, rotation);
            root.layer = gameObject.layer;

            var body = root.AddComponent<Rigidbody>();
            body.mass = 1000f;

            var collider = root.AddComponent<CapsuleCollider>();
            collider.direction = 2; // Z ekseni
            collider.radius = 1.2f;
            collider.height = 9f;

            GameObject modelSource = data.modelPrefab != null ? data.modelPrefab : placeholderModel;
            if (modelSource != null)
            {
                var model = Instantiate(modelSource, root.transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            }

            return root.AddComponent<AircraftController>();
        }

        private void OnCrashed(Collision _) => _crashTime = Time.time;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                for (int i = 0; i < Mathf.Min(aircraft.Length, 9); i++)
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame) Spawn(i);

                if (keyboard.rKey.wasPressedThisFrame) Spawn(selectedIndex);
                if (keyboard.tKey.wasPressedThisFrame)
                    GameSettings.ControlScheme = GameSettings.ControlScheme == ControlScheme.Joystick
                        ? ControlScheme.Tilt
                        : ControlScheme.Joystick;
            }

            if (_crashTime > 0f && Time.time - _crashTime > restartDelay) Spawn(selectedIndex);

            // Test alanının dışına çıkınca başa dön.
            if (_current != null && !_current.IsCrashed)
            {
                Vector3 p = _current.transform.position;
                if (Mathf.Abs(p.x) > worldHalfSize || Mathf.Abs(p.z) > worldHalfSize || p.y > 1500f) Spawn(selectedIndex);
            }
        }

        /// <summary>UI düğmesi için: sıradaki uçağa geç.</summary>
        public void NextAircraft() => Spawn((selectedIndex + 1) % Mathf.Max(1, aircraft.Length));
    }
}
