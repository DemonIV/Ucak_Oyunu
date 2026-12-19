using System.Collections;
using UcakOyunu.Core;
using UcakOyunu.Monetization;
using UcakOyunu.UI;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>Kazada "reklamla devam et / tekrar / bitir" paneli açan modların (Arcade, Dogfight, Serbest Uçuş) ortak akışı.</summary>
    public abstract class RevivableMode : CourseModeBase
    {
        [Header("Kaza ve devam")]
        [SerializeField] private CrashPanel crashPanel;
        [SerializeField] private float crashPanelDelay = 1.1f;

        protected int RevivesUsed { get; private set; }

        /// <summary>Kaza panelindeki ilerleme yazısı ("Halka 3/10").</summary>
        protected abstract string CrashProgress { get; }
        /// <summary>Kazada ceza yok: panel açılmadan kaldığı yerden devam eder (eğitim, gezinti).</summary>
        protected virtual bool ReviveIsFree => false;
        /// <summary>Uçak yeniden havada; HUD geri geldi.</summary>
        protected virtual void OnRevived() { }

        protected override void OnPrepared()
        {
            crashPanel.ReviveClicked += OnReviveClicked;
            crashPanel.GiveUpClicked += OnGiveUpClicked;
            crashPanel.RetryClicked += Restart;
        }

        protected override void HandleCrash() => StartCoroutine(CrashRoutine());

        private IEnumerator CrashRoutine()
        {
            yield return new WaitForSeconds(crashPanelDelay);

            if (ReviveIsFree)
            {
                hud.ShowMessage("Sorun değil, tekrar dene!", new Color(1f, 0.85f, 0.4f), 1.2f);
                yield return new WaitForSeconds(0.5f);
                ReviveNow();
                yield break;
            }

            bool canRevive = RevivesUsed < Config.economy.revivesPerRun &&
                             GameServices.Ads.IsRewardedReady(AdPlacements.Revive);
            hud.SetControlsVisible(false);
            crashPanel.Show(canRevive, CrashProgress);
        }

        private void OnReviveClicked()
        {
            GameServices.Ads.ShowRewarded(AdPlacements.Revive, rewarded =>
            {
                if (!rewarded || State != RunState.Crashed) return;
                RevivesUsed++;
                crashPanel.Hide();
                ReviveNow();
            });
        }

        private void ReviveNow()
        {
            Respawn();
            hud.SetControlsVisible(true);
            State = RunState.Flying;
            OnRevived();
        }

        private void OnGiveUpClicked()
        {
            crashPanel.Hide();
            Finish(false);
        }
    }
}
