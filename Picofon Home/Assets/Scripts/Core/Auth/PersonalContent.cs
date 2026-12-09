using Picofon.Core.Auth.Components;
using Picofon.Core.Auth.DTOs;
using Picofon.Core.Auth.Panels;
using Picofon.Utils;

namespace Picofon.Core.Auth
{
    using System;
    using System.Globalization;
    using System.Text;
    using TMPro;
    using UnityEngine;

    public class PersonalContent : MonoBehaviour
    {
        # region References

        [SerializeField]
        private RectTransform _panel;

        [SerializeField]
        private UIManager _uiManager;

        [SerializeField]
        private TMP_InputField _nameInput;

        [SerializeField]
        private TMP_InputField _lastNameInput;

        [SerializeField]
        private TMP_InputField _ageInput;

        [SerializeField]
        private CustomButton _submit;

        [SerializeField]
        private SimpleButton _advice;

        [SerializeField]
        private GameObject _advicePanel;

        #endregion

        public event Action OnValidationSuccess;

        public void Start()
        {
            _submit.Interactable = false;
            _submit.OnClick += OnSubmit;

            _advicePanel.SetActive(false);

            _advice.OnClick += () =>
            {
                _advicePanel.transform.position = _advice.transform.position;

                RectTransform panelRect = _advicePanel.GetComponent<RectTransform>();

                panelRect.anchoredPosition += new Vector2(-24, 0);

                _advicePanel.SetActive(!_advicePanel.activeSelf);
            };

            _ageInput.onValidateInput = ValidateDateChar;

            // Punto 53: basta escribir los números (01022021); las barras se
            // ponen solas y el teclado del móvil es numérico.
            _ageInput.contentType = TMP_InputField.ContentType.Custom;
            _ageInput.keyboardType = TouchScreenKeyboardType.NumberPad;
            _ageInput.characterLimit = 10;
            _ageInput.onValueChanged.AddListener(FormatDate);

            // Se valida mientras se escribe: antes solo al salir del campo, y al
            // tocar un campo se desactivaba Continuar, así que en el móvil (con
            // el teclado abierto) el primer toque en Continuar no hacía nada.
            CreateHint();

            _nameInput.onValueChanged.AddListener(ValidateInputs);
            _lastNameInput.onValueChanged.AddListener(ValidateInputs);
            _ageInput.onValueChanged.AddListener(ValidateInputs);

            OnEnable();
            ValidateInputs(string.Empty);
        }

        public void SetUpdateData(ChildDataDTO data)
        {
            _nameInput.text = data.FirstName;
            _lastNameInput.text = data.LastName;
            _ageInput.text = DateTime.Parse(data.BirthDate).ToString("dd/MM/yyyy");
        }

        /// <summary>Recupera lo ya escrito al volver desde la pantalla siguiente.</summary>
        public void Restore(CreateChildDTO data)
        {
            _nameInput.text = data.FirstName;
            _lastNameInput.text = data.LastName;
            _ageInput.text = DateTime
                .ParseExact(data.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture)
                .ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

            _submit.Interactable = true;
            SetHint(string.Empty);
        }

        public void OnEnable()
        {
            if (RegisterChild.IsUpdate)
            {
                _submit.Interactable = true;
                SetHint(string.Empty);
            }
        }

        public void OnDisable()
        {
            _nameInput.text = string.Empty;
            _lastNameInput.text = string.Empty;
            _ageInput.text = string.Empty;

            // Con el formulario vacío no se puede continuar.
            _submit.Interactable = false;
        }

        public bool CanSubmit()
        {
            return _submit.Interactable;
        }

        public void SetData(CreateChildDTO data)
        {
            data.FirstName = _nameInput.text;
            data.LastName = _lastNameInput.text;

            string formattedDate =
                $"{_ageInput.text.Substring(6, 4)}-{_ageInput.text.Substring(3, 2)}-{_ageInput.text[..2]}";

            data.BirthDate = formattedDate;
        }

        private void ValidateInputs(string _)
        {
            // Basta un nombre o alias no vacío (antes pedía 3 letras y un niño
            // llamado "Qa" o "Li" no podía continuar). El backend solo exige
            // que no esté vacío.
            bool hasName = !string.IsNullOrWhiteSpace(_nameInput.text);
            bool hasDate = _ageInput.text.Length >= 10;
            bool started = _nameInput.text.Length + _lastNameInput.text.Length + _ageInput.text.Length > 0;

            _submit.Interactable = hasName && hasDate;

            // Con Continuar desactivado se dice qué falta, para que no parezca
            // que la app se ha quedado colgada. Con el formulario vacío se deja
            // el "* Campo obligatorio" de siempre.
            string hint = string.Empty;

            if (started && !hasName)
                hint = Catalan ? "Falta el nom del nen o la nena." : "Falta el nombre del niño o la niña.";
            else if (started && !hasDate)
                hint = Catalan ? "Falta la data completa, ex. 01/02/2021" : "Falta la fecha completa, ej. 01/02/2021";

            SetHint(hint);
        }

        private static bool Catalan => GamePrefs.PreferredLanguage == "CA";

        private TextMeshProUGUI _hint;
        private GameObject _requiredLabel;

        /// <summary>
        /// Texto de ayuda creado en código en el sitio de "* Campo obligatorio",
        /// que se oculta mientras se ve la ayuda.
        /// </summary>
        private void CreateHint()
        {
            if (_hint != null)
                return;

            TMP_Text label = null;

            foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.text != null && t.text.Contains("obligatori"))
                {
                    label = t;
                    break;
                }
            }

            if (label == null)
                return;

            _requiredLabel = label.gameObject;

            GameObject go = Instantiate(label.gameObject, label.transform.parent);
            go.name = "Hint Continuar";
            go.transform.SetSiblingIndex(label.transform.GetSiblingIndex() + 1);

            // La copia no debe seguir la traducción del original.
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
            {
                if (m is TMP_Text)
                    continue;

                if (Application.isPlaying)
                    Destroy(m);
                else
                    DestroyImmediate(m);
            }

            _hint = go.GetComponent<TextMeshProUGUI>();
            _hint.color = new Color32(196, 72, 40, 255);
            _hint.fontStyle |= FontStyles.Bold;
            _hint.raycastTarget = false;
            _hint.text = string.Empty;
            go.SetActive(false);
        }

        private void SetHint(string text)
        {
            if (_hint == null)
                return;

            _hint.text = text;
            _hint.gameObject.SetActive(text.Length > 0);
            _requiredLabel.SetActive(text.Length == 0);
        }

        private void OnSubmit()
        {
            if (!ValidateDate(_ageInput.text))
            {
                _ = _uiManager.ShowModal(
                    new ModalData
                    {
                        Title = "Error",
                        Message = UiLanguage.Text(
                            "La fecha de nacimiento no es válida. El niño o niña debe tener entre 3 y 6 años. Revisa la fecha e inténtalo de nuevo.",
                            "La data de naixement no és vàlida. L'infant ha de tenir entre 3 i 6 anys. Revisa la data i torna-ho a provar."
                        ),
                        Panel = _panel,
                    }
                );

                return;
            }

            OnValidationSuccess?.Invoke();
        }

        private bool ValidateDate(string date)
        {
            if (
                !DateTime.TryParseExact(
                    date,
                    "dd/MM/yyyy",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime birthDate
                )
            )
            {
                PerformanceLog.Log("Fecha de nacimiento no tiene el formato correcto.");
                return false;
            }

            DateTime today = DateTime.Today;

            int age = today.Year - birthDate.Year;

            if (birthDate > today.AddYears(-age))
                age--;

            // Igual que el backend: solo hay home discovery de 3 a 6 años
            // (36 a 83 meses). Con 7 años el niño se creaba sin niveles.
            return age >= 3 && age <= 6;
        }

        private char ValidateDateChar(string text, int charIndex, char addedChar)
        {
            // Solo números; las barras las añade FormatDate.
            return char.IsDigit(addedChar) || addedChar == '/' ? addedChar : '\0';
        }

        private bool _formatting;

        /// <summary>Convierte lo escrito a dd/mm/aaaa añadiendo las barras.</summary>
        private void FormatDate(string value)
        {
            if (_formatting)
                return;

            StringBuilder digits = new();

            foreach (char c in value)
            {
                if (char.IsDigit(c) && digits.Length < 8)
                    digits.Append(c);
            }

            StringBuilder formatted = new();

            for (int i = 0; i < digits.Length; i++)
            {
                if (i == 2 || i == 4)
                    formatted.Append('/');

                formatted.Append(digits[i]);
            }

            string result = formatted.ToString();

            // Al borrar justo después de una barra, que no vuelva a aparecer.
            if (value.EndsWith("/") && result.Length < value.Length && digits.Length is 2 or 4)
                result += "/";

            if (result == value)
                return;

            _formatting = true;
            _ageInput.SetTextWithoutNotify(result);
            _ageInput.caretPosition = result.Length;
            _ageInput.stringPosition = result.Length;
            _formatting = false;

            ValidateInputs(result);
        }
    }
}
