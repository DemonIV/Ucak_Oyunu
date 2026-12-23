using System;
using UnityEngine;

namespace UcakOyunu.Core
{
    public enum ControlScheme
    {
        /// <summary>Ekrandaki sanal joystick (varsayılan).</summary>
        Joystick = 0,
        /// <summary>Telefonu eğerek (ivmeölçer).</summary>
        Tilt = 1
    }

    /// <summary>
    /// Oyuncu tercihleri. Küçük ve kritik olmayan veriler olduğu için PlayerPrefs'te tutulur
    /// (ilerleme/ekonomi verisi SaveService'te tutulacak).
    /// </summary>
    public static class GameSettings
    {
        private const string KeyScheme = "settings.controlScheme";
        private const string KeyInvertPitch = "settings.invertPitch";
        private const string KeySensitivity = "settings.sensitivity";
        private const string KeyAutoLevel = "settings.autoLevel";
        private const string KeyAutoFire = "settings.autoFire";
        private const string KeyCockpitView = "settings.cockpitView";
        private const string KeyMap = "settings.map";
        private const string KeyNight = "settings.night";

        public static event Action Changed;

        public static ControlScheme ControlScheme
        {
            get => (ControlScheme)PlayerPrefs.GetInt(KeyScheme, (int)ControlScheme.Joystick);
            set { PlayerPrefs.SetInt(KeyScheme, (int)value); Save(); }
        }

        /// <summary>true: joystick yukarı = burun aşağı (uçuş simülatörü tarzı).</summary>
        public static bool InvertPitch
        {
            get => PlayerPrefs.GetInt(KeyInvertPitch, 0) == 1;
            set { PlayerPrefs.SetInt(KeyInvertPitch, value ? 1 : 0); Save(); }
        }

        /// <summary>0.5 - 2.0 arası hassasiyet.</summary>
        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat(KeySensitivity, 1f);
            set { PlayerPrefs.SetFloat(KeySensitivity, Mathf.Clamp(value, 0.5f, 2f)); Save(); }
        }

        public static bool AutoLevel
        {
            get => PlayerPrefs.GetInt(KeyAutoLevel, 1) == 1;
            set { PlayerPrefs.SetInt(KeyAutoLevel, value ? 1 : 0); Save(); }
        }

        /// <summary>Dogfight'ta nişan hedefteyken makineli kendiliğinden ateş eder (varsayılan açık: sağ başparmak boost/füzeye kalır).</summary>
        public static bool AutoFire
        {
            get => PlayerPrefs.GetInt(KeyAutoFire, 1) == 1;
            set { PlayerPrefs.SetInt(KeyAutoFire, value ? 1 : 0); Save(); }
        }

        /// <summary>
        /// Uçuşta kokpit (iç) görünümü; kapalıyken kamera uçağı arkadan izler. Uçuşta değişir, Changed olayını tetiklemez
        /// (tilt kalibrasyonu sıfırlanmasın).
        /// </summary>
        public static bool CockpitView
        {
            get => PlayerPrefs.GetInt(KeyCockpitView, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyCockpitView, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Menüde seçilen harita (MapData.id; boşsa varsayılan harita). Changed olayını tetiklemez.</summary>
        public static string SelectedMapId
        {
            get => PlayerPrefs.GetString(KeyMap, string.Empty);
            set
            {
                PlayerPrefs.SetString(KeyMap, value ?? string.Empty);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Gece uçuşu (menüde haritanın altından seçilir). Changed olayını tetiklemez.</summary>
        public static bool NightMode
        {
            get => PlayerPrefs.GetInt(KeyNight, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyNight, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
