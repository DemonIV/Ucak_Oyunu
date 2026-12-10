using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UcakOyunu.Core
{
    /// <summary>
    /// Sahneler arası yaşayan obje: kaydı toplu yazar, uygulama arka plana geçince kaydeder,
    /// sahne geçişlerinde ekranı karartıp açar.
    /// </summary>
    public sealed class ServicesHost : MonoBehaviour
    {
        private const float FadeDuration = 0.25f;

        private CanvasGroup _fade;
        private bool _loading;

        public bool IsLoading => _loading;

        private void Awake() => CreateFader();

        private void LateUpdate() => GameServices.FlushIfDirty();

        private void OnApplicationPause(bool paused)
        {
            if (paused) GameServices.Save();
        }

        private void OnApplicationQuit() => GameServices.Save();

        public void LoadScene(string sceneName)
        {
            if (_loading) return;
            StartCoroutine(LoadRoutine(sceneName));
        }

        private IEnumerator LoadRoutine(string sceneName)
        {
            _loading = true;
            GameServices.Save();
            yield return Fade(0f, 1f);

            Time.timeScale = 1f;
            var op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone) yield return null;

            yield return Fade(1f, 0f);
            _loading = false;
        }

        private IEnumerator Fade(float from, float to)
        {
            _fade.blocksRaycasts = true;
            float t = 0f;
            while (t < FadeDuration)
            {
                t += Time.unscaledDeltaTime;
                _fade.alpha = Mathf.Lerp(from, to, t / FadeDuration);
                yield return null;
            }
            _fade.alpha = to;
            _fade.blocksRaycasts = to > 0.5f;
        }

        private void CreateFader()
        {
            var go = new GameObject("ScreenFader", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            go.AddComponent<GraphicRaycaster>();
            _fade = go.AddComponent<CanvasGroup>();
            _fade.alpha = 0f;
            _fade.blocksRaycasts = false;

            var image = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(go.transform, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.color = new Color(0.02f, 0.03f, 0.05f, 1f);
        }
    }
}
