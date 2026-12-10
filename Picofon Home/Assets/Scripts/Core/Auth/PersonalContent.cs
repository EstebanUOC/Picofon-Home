using Picofon.Core.Auth.Components;
using Picofon.Core.Auth.DTOs;
using Picofon.Core.Auth.Panels;
using Picofon.Utils;

namespace Picofon.Core.Auth
{
    using System;
    using System.Globalization;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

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

            // Fecha de nacimiento: se elige mes y año en un selector (el día no
            // se pide; se envía el 1). Solo se ofrecen fechas de 3 a 6 años.
            SetUpBirthPicker();

            // Se valida mientras se escribe: antes solo al salir del campo, y al
            // tocar un campo se desactivaba Continuar, así que en el móvil (con
            // el teclado abierto) el primer toque en Continuar no hacía nada.
            CreateHint();

            _nameInput.onValueChanged.AddListener(ValidateInputs);
            _lastNameInput.onValueChanged.AddListener(ValidateInputs);

            OnEnable();
            ValidateInputs(string.Empty);
        }

        public void SetUpdateData(ChildDataDTO data)
        {
            _nameInput.text = data.FirstName;
            _lastNameInput.text = data.LastName;
            DateTime date = DateTime.Parse(data.BirthDate, CultureInfo.InvariantCulture);
            SetBirth(date.Month, date.Year);
        }

        /// <summary>Recupera lo ya escrito al volver desde la pantalla siguiente.</summary>
        public void Restore(CreateChildDTO data)
        {
            _nameInput.text = data.FirstName;
            _lastNameInput.text = data.LastName;
            DateTime date = DateTime.ParseExact(data.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            SetBirth(date.Month, date.Year);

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
            SetBirth(0, 0);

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

            data.BirthDate = $"{_birthYear:0000}-{_birthMonth:00}-01";
        }

        private void ValidateInputs(string _)
        {
            // Basta un nombre o alias no vacío (antes pedía 3 letras y un niño
            // llamado "Qa" o "Li" no podía continuar). El backend solo exige
            // que no esté vacío.
            bool hasName = !string.IsNullOrWhiteSpace(_nameInput.text);
            bool hasDate = _birthMonth > 0 && _birthYear > 0;
            bool started = _nameInput.text.Length + _lastNameInput.text.Length > 0 || hasDate;

            _submit.Interactable = hasName && hasDate;

            // Con Continuar desactivado se dice qué falta, para que no parezca
            // que la app se ha quedado colgada. Con el formulario vacío se deja
            // el "* Campo obligatorio" de siempre.
            string hint = string.Empty;

            if (started && !hasName)
                hint = Catalan ? "Falta el nom del nen o la nena." : "Falta el nombre del niño o la niña.";
            else if (started && !hasDate)
                hint = Catalan ? "Falta triar el mes i l'any de naixement." : "Falta elegir el mes y el año de nacimiento.";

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
            if (!IsValidBirth(_birthMonth, _birthYear))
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

        private int _birthMonth;
        private int _birthYear;

        /// <summary>
        /// Igual que el backend: solo hay niveles de 3 a 6 años (36 a 83 meses),
        /// contando la edad desde el día 1 del mes elegido.
        /// </summary>
        private static bool IsValidBirth(int month, int year)
        {
            if (month < 1 || month > 12 || year < 1)
                return false;

            DateTime today = DateTime.Today;
            int months = (today.Year - year) * 12 + today.Month - month;
            return months >= 36 && months <= 83;
        }

        private static readonly string[] MonthsEs =
        {
            "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
            "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre",
        };

        private static readonly string[] MonthsCa =
        {
            "Gener", "Febrer", "Març", "Abril", "Maig", "Juny",
            "Juliol", "Agost", "Setembre", "Octubre", "Novembre", "Desembre",
        };

        private static string MonthName(int month) => (Catalan ? MonthsCa : MonthsEs)[month - 1];

        private void SetBirth(int month, int year)
        {
            _birthMonth = month;
            _birthYear = year;

            _ageInput.SetTextWithoutNotify(month > 0 && year > 0 ? $"{MonthName(month)} {year}" : string.Empty);

            if (_hint != null)
                ValidateInputs(string.Empty);
        }

        private void SetUpBirthPicker()
        {
            _ageInput.readOnly = true;

            if (_ageInput.placeholder is TMP_Text placeholder)
                placeholder.text = Catalan ? "Mes i any" : "Mes y año";

            // Una capa transparente encima del campo recibe el toque, así no se
            // abre el teclado.
            GameObject cover = new("Birth Picker Opener", typeof(RectTransform), typeof(Image), typeof(Button));
            cover.transform.SetParent(_ageInput.transform, false);
            RectTransform rect = cover.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            cover.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            cover.GetComponent<Button>().onClick.AddListener(OpenBirthPicker);
        }

        private GameObject _picker;

        private void OpenBirthPicker()
        {
            if (_picker != null)
                Destroy(_picker);

            Canvas root = _ageInput.GetComponentInParent<Canvas>().rootCanvas;
            RectTransform rootRect = (RectTransform)root.transform;
            Vector2 size = rootRect.rect.size;
            TMP_FontAsset font = _ageInput.textComponent.font;

            int month = _birthMonth;
            int year = _birthYear;

            _picker = new GameObject("Birth Picker", typeof(RectTransform), typeof(Image), typeof(Button));
            _picker.transform.SetParent(root.transform, false);
            RectTransform pickerRect = (RectTransform)_picker.transform;
            pickerRect.anchorMin = Vector2.zero;
            pickerRect.anchorMax = Vector2.one;
            pickerRect.offsetMin = pickerRect.offsetMax = Vector2.zero;
            _picker.GetComponent<Image>().color = new Color(0, 0, 0, 0.55f);
            _picker.GetComponent<Button>().onClick.AddListener(() => Destroy(_picker));

            float unit = Mathf.Min(size.x * 0.9f / 12f, size.y * 0.92f / 9.4f);
            float width = unit * 12f;

            RectTransform card = PickerBox(_picker.transform, new Vector2(width, unit * 9.4f), Vector2.zero, Color.white, null);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            PickerLabel(card, Catalan ? "Mes i any de naixement" : "Mes y año de nacimiento", font, unit * 0.62f,
                new Vector2(0, unit * 3.95f), new Vector2(width, unit), new Color32(70, 60, 120, 255));

            DateTime today = DateTime.Today;
            int firstYear = today.AddMonths(-83).Year;
            int lastYear = today.AddMonths(-36).Year;
            int years = lastYear - firstYear + 1;

            Button[] yearButtons = new Button[years];
            Button[] monthButtons = new Button[12];
            Button ok = null;

            Color32 normal = new(236, 233, 248, 255);
            Color32 selected = new(92, 70, 190, 255);
            Color32 disabled = new(245, 245, 245, 255);

            void Refresh()
            {
                for (int i = 0; i < years; i++)
                    Paint(yearButtons[i], firstYear + i == year, true);

                for (int m = 1; m <= 12; m++)
                {
                    bool valid = year == 0 || IsValidBirth(m, year);
                    Paint(monthButtons[m - 1], m == month && valid, valid);
                }

                bool ready = IsValidBirth(month, year);
                ok.interactable = ready;
                ok.GetComponent<Image>().color = ready ? new Color32(76, 186, 80, 255) : new Color32(200, 200, 200, 255);
                ok.GetComponentInChildren<TMP_Text>().color = Color.white;
            }

            void Paint(Button button, bool isSelected, bool enabled)
            {
                button.interactable = enabled;
                button.GetComponent<Image>().color = isSelected ? selected : enabled ? normal : disabled;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>();
                label.color = isSelected ? Color.white : enabled ? new Color32(50, 45, 80, 255) : new Color32(190, 190, 190, 255);
            }

            // Años en una fila.
            float yearWidth = (width - unit) / years;

            for (int i = 0; i < years; i++)
            {
                int value = firstYear + i;
                float x = -width / 2 + unit / 2 + yearWidth * (i + 0.5f);
                yearButtons[i] = PickerButton(card, value.ToString(), font, unit * 0.6f,
                    new Vector2(x, unit * 2.7f), new Vector2(yearWidth - unit * 0.2f, unit * 1.15f));
                yearButtons[i].onClick.AddListener(() =>
                {
                    year = value;
                    if (!IsValidBirth(month, year))
                        month = 0;
                    Refresh();
                });
            }

            // Meses en 4 columnas x 3 filas.
            float monthWidth = (width - unit) / 4f;

            for (int m = 1; m <= 12; m++)
            {
                int value = m;
                int col = (m - 1) % 4;
                int row = (m - 1) / 4;
                float x = -width / 2 + unit / 2 + monthWidth * (col + 0.5f);
                float y = unit * 1.2f - row * unit * 1.35f;
                monthButtons[m - 1] = PickerButton(card, MonthName(m), font, unit * 0.46f,
                    new Vector2(x, y), new Vector2(monthWidth - unit * 0.2f, unit * 1.15f));
                monthButtons[m - 1].onClick.AddListener(() =>
                {
                    month = value;
                    Refresh();
                });
            }

            ok = PickerButton(card, Catalan ? "D'acord" : "Aceptar", font, unit * 0.55f,
                new Vector2(0, -unit * 3.6f), new Vector2(unit * 4f, unit * 1.2f));
            ok.onClick.AddListener(() =>
            {
                SetBirth(month, year);
                Destroy(_picker);
            });

            Refresh();
        }

        private static RectTransform PickerBox(Transform parent, Vector2 size, Vector2 position, Color color, string name)
        {
            GameObject go = new(name ?? "Box", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static TMP_Text PickerLabel(Transform parent, string text, TMP_FontAsset font, float fontSize, Vector2 position, Vector2 size, Color color)
        {
            GameObject go = new("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            label.enableWordWrapping = false;
            label.enableAutoSizing = true;
            label.fontSizeMax = fontSize;
            label.fontSizeMin = fontSize * 0.5f;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return label;
        }

        private static Button PickerButton(Transform parent, string text, TMP_FontAsset font, float fontSize, Vector2 position, Vector2 size)
        {
            RectTransform box = PickerBox(parent, size, position, Color.white, text);
            Button button = box.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            PickerLabel(box, text, font, fontSize, Vector2.zero, size * new Vector2(0.9f, 1f), Color.black);
            return button;
        }
    }
}
