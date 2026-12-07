namespace Picofon.Utils
{
    using UnityEngine;
    using UnityEngine.Localization;
    using UnityEngine.Localization.Settings;

    public static class GamePrefs
    {
        /// <summary>
        /// "CA" o "ES". Si todavía no se ha guardado, es el idioma que muestra la
        /// interfaz, y si aún no hay ninguno, castellano (punto 27).
        /// </summary>
        public static string PreferredLanguage
        {
            get
            {
                if (PlayerPrefs.HasKey(nameof(PreferredLanguage)))
                {
                    return PlayerPrefs.GetString(nameof(PreferredLanguage), "ES");
                }

                Locale locale = LocalizationSettings.HasSettings
                    ? LocalizationSettings.SelectedLocale
                    : null;

                return locale != null && locale.Identifier.Code.StartsWith("ca") ? "CA" : "ES";
            }
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    return;
                }

                value = value[0] == 'C' ? "CA" : "ES";

                if (PlayerPrefs.HasKey(nameof(PreferredLanguage)) && PreferredLanguage == value)
                {
                    return;
                }

                ApplyLocale(value);

                PlayerPrefs.SetString(nameof(PreferredLanguage), value);
                Save();
            }
        }

        /// <summary>Si el usuario ya ha elegido idioma en la pantalla de banderas.</summary>
        public static bool HasChosenLanguage
        {
            get => PlayerPrefs.GetInt(nameof(HasChosenLanguage), 0) == 1;
            set
            {
                PlayerPrefs.SetInt(nameof(HasChosenLanguage), value ? 1 : 0);
                Save();
            }
        }

        /// <summary>Pone la interfaz en el idioma dado ("CA" o "ES").</summary>
        public static void ApplyLocale(string language)
        {
            string code = !string.IsNullOrEmpty(language) && language[0] == 'C' ? "ca" : "es";

            Locale locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(code));

            if (locale != null && LocalizationSettings.SelectedLocale != locale)
            {
                LocalizationSettings.SelectedLocale = locale;
            }
        }

        public static LanguageID PreferredLanguageID
        {
            get
            {
                string language = PreferredLanguage;

                if (language[0] != 'C')
                {
                    return LanguageID.Spanish;
                }

                return LanguageID.Catalan;
            }
            set
            {
                // El setter de texto ya evita trabajo si no cambia nada.
                if (value == LanguageID.Catalan)
                {
                    PreferredLanguage = "CA";
                }
                else
                {
                    PreferredLanguage = "ES";
                }
            }
        }

        public static int LastCompletedLevel
        {
            get => PlayerPrefs.GetInt(nameof(LastCompletedLevel), 0);
            set
            {
                PlayerPrefs.SetInt(nameof(LastCompletedLevel), value);
                Save();
            }
        }

        public static bool HasAcceptedTerms
        {
            get => PlayerPrefs.GetInt(nameof(HasAcceptedTerms), 0) == 1;
            set
            {
                PlayerPrefs.SetInt(nameof(HasAcceptedTerms), value ? 1 : 0);
                Save();
            }
        }

        public static bool DebugMode;

        public static void ClearAll()
        {
            // El idioma es una preferencia del dispositivo, no de la sesión: se
            // conserva al cerrar sesión, igual que la elección de la pantalla de
            // banderas.
            bool hadLanguage = PlayerPrefs.HasKey(nameof(PreferredLanguage));
            string language = PlayerPrefs.GetString(nameof(PreferredLanguage), string.Empty);
            bool chosen = HasChosenLanguage;

            PlayerPrefs.DeleteAll();

            if (hadLanguage && !string.IsNullOrEmpty(language))
            {
                PlayerPrefs.SetString(nameof(PreferredLanguage), language);
            }

            if (chosen)
            {
                PlayerPrefs.SetInt(nameof(HasChosenLanguage), 1);
            }

            Save();
        }

        private static void Save()
        {
            PlayerPrefs.Save();
        }
    }
}
