using System;

namespace UcakOyunu.Monetization
{
    /// <summary>Reklam yerleşim kimlikleri (LevelPlay panelindeki placement adlarıyla aynı tutulmalı).</summary>
    public static class AdPlacements
    {
        public const string DoubleCoins = "sonuc_x2_coin";
        public const string Revive = "devam_et";
        public const string FreeCoins = "bedava_coin";
    }

    /// <summary>
    /// Reklam sağlayıcı soyutlaması. Faz 3'te <see cref="FakeAdService"/> kullanılır;
    /// Faz 5'te LevelPlay uygulaması bu arayüzün arkasına takılır, oyun kodu değişmez.
    /// </summary>
    public interface IAdService
    {
        bool IsRewardedReady(string placement);

        /// <summary>Ödüllü reklamı gösterir. onComplete(true) = ödül hak edildi.</summary>
        void ShowRewarded(string placement, Action<bool> onComplete);
    }
}
