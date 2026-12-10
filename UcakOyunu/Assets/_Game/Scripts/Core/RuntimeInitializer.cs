using UnityEngine;

namespace UcakOyunu.Core
{
    /// <summary>Her sahneden önce çalışan mobil ayarlar.</summary>
    public static class RuntimeInitializer
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            // Mobilde varsayılan 30 FPS'tir; uçuş için 60 hedefle (ayarlardan düşürülebilir hale getirilecek).
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
