using System.Collections;
using UnityEngine;

namespace UcakOyunu.Core
{
    /// <summary>
    /// İlk sahne: servisleri başlatır ve oyuncuyu yönlendirir. İlk açılışta menü göstermeden doğrudan
    /// eğitim uçuşuna (hedef: 30 sn içinde havada), sonraki açılışlarda Hangar'a.
    /// </summary>
    public sealed class BootLoader : MonoBehaviour
    {
        [SerializeField] private float minimumSplash = 0.4f;

        private IEnumerator Start()
        {
            GameServices.EnsureInitialized();
            yield return new WaitForSecondsRealtime(minimumSplash);

            var config = GameServices.Config;
            if (!GameServices.Profile.tutorialCompleted && config.tutorialCourse != null)
                SceneFlow.PlayCourse(config.tutorialCourse);
            else
                SceneFlow.GoToHangar();
        }
    }
}
