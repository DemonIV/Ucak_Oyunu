using System.Collections;
using UnityEngine;

namespace UcakOyunu.Modes
{
    public enum GateState
    {
        Upcoming,
        Next,
        Passed,
        Missed
    }

    /// <summary>
    /// Tek bir halka kapısının görseli. Geçiş algılaması <see cref="ArcadeMode"/>'da (hızlı uçakta tetikleyici
    /// kaçırmasın diye düzlem kesişimiyle) yapılır; burada sadece durum ve animasyon var. Çarpıştırıcısı yoktur.
    /// </summary>
    public sealed class RingGate : MonoBehaviour
    {
        [SerializeField] private MeshRenderer ringRenderer;
        [SerializeField] private Material upcomingMaterial;
        [SerializeField] private Material nextMaterial;
        [SerializeField] private Material passedMaterial;
        [SerializeField] private Material missedMaterial;

        private Vector3 _baseScale;
        private Coroutine _animation;

        public int Index { get; private set; }
        public GatePose Pose { get; private set; }
        public GateState State { get; private set; }
        public Vector3 Position => Pose.position;
        public Vector3 Forward => Pose.forward;
        public float Radius => Pose.radius;

        public static RingGate Create(Transform parent, int index, GatePose pose, Material upcoming, Material next,
            Material passed, Material missed)
        {
            var go = new GameObject($"Gate_{index + 1:00}");
            go.transform.SetParent(parent, false);

            var visual = new GameObject("Ring");
            visual.transform.SetParent(go.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = RingMesh.Shared;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var gate = go.AddComponent<RingGate>();
            gate.ringRenderer = renderer;
            gate.upcomingMaterial = upcoming;
            gate.nextMaterial = next;
            gate.passedMaterial = passed;
            gate.missedMaterial = missed;
            gate.Setup(index, pose);
            return gate;
        }

        public void Setup(int index, GatePose pose)
        {
            Index = index;
            Pose = pose;
            transform.SetPositionAndRotation(pose.position, pose.Rotation);
            _baseScale = Vector3.one * pose.radius;
            transform.localScale = _baseScale;
            SetState(GateState.Upcoming, false);
        }

        public void SetState(GateState state, bool animate = true)
        {
            State = state;
            if (_animation != null) StopCoroutine(_animation);
            _animation = null;
            gameObject.SetActive(true);
            transform.localScale = _baseScale;

            ringRenderer.sharedMaterial = state switch
            {
                GateState.Next => nextMaterial,
                GateState.Passed => passedMaterial,
                GateState.Missed => missedMaterial,
                _ => upcomingMaterial
            };

            if (!animate) return;
            if (state == GateState.Passed) _animation = StartCoroutine(Burst(1.35f, 0.35f));
            else if (state == GateState.Missed) _animation = StartCoroutine(Burst(0.6f, 0.6f));
            else if (state == GateState.Next) _animation = StartCoroutine(Pulse());
        }

        /// <summary>Halkanın merkezinden geçiş düzlemine göre işaretli uzaklık (önünde negatif).</summary>
        public float SignedDistance(Vector3 point) => Vector3.Dot(point - Pose.position, Pose.forward);

        private IEnumerator Burst(float endScale, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                transform.localScale = _baseScale * Mathf.Lerp(1f, endScale, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            gameObject.SetActive(false);
            _animation = null;
        }

        private IEnumerator Pulse()
        {
            while (true)
            {
                float k = 1f + Mathf.Sin(Time.time * 6f) * 0.04f;
                transform.localScale = _baseScale * k;
                yield return null;
            }
        }
    }
}
