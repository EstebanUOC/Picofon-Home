using Picofon.Core.Auth.Components;
using Picofon.Utils;

namespace Picofon.Core.Auth.Modals
{
    using System;
    using TMPro;
    using UnityEngine;

    public class OptionsMenu : MonoBehaviour
    {
        # region References

        [SerializeField]
        private Modal _modal;

        [SerializeField]
        private ComboBox _languageComboBox;

        [SerializeField]
        private CustomButton _saveButton;

        [SerializeField]
        private CustomButton _creditsButton;

        [SerializeField]
        private TMP_Text _versionText;

        # endregion

        public GenericEventChannel EventChannel;

        public void Awake()
        {
            _saveButton.OnClick += HandleSave;

            _creditsButton.OnClick += HandleCredits;

            // Puntos 15 y 16: el menú de opciones ya no muestra los créditos
            // ni la versión de la app (se oculta el bloque "Version" entero).
            _creditsButton.gameObject.SetActive(false);
            _versionText.transform.parent.gameObject.SetActive(false);

            string preferredLanguage = GamePrefs.PreferredLanguage;

            if (preferredLanguage[0] == 'C')
                return;

            if (Enum.TryParse(preferredLanguage, out LanguageCode language))
            {
                _languageComboBox.SetSelectedLanguage(language);
            }
        }

        public void Show()
        {
            gameObject.SetActive(true);
        }

        public void SetVersionText(float version)
        {
            _versionText.text = version.ToString("0.00");
        }

        private void HandleSave()
        {
            GamePrefs.PreferredLanguage = _languageComboBox.GetSelectedLanguage().ToString();

            EventChannel.Raise();
        }

        private void HandleCredits()
        {
            EventChannel.Raise();

            _modal.ShowCredits();
        }
    }
}
