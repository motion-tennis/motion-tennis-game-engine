using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MotionTennis.Presentation
{
    public enum FirstUsePanel { Home, Controllers, Help, Settings, Connected, Quit }
    [Serializable]
    public sealed class FirstUseBindings
    {
        public GameObject[] Panels;
        public Selectable[] Defaults;
        public Button Play, Controllers, Help, Settings, Quit, Connected;
        public Button[] Back, LocalPreview;
        public Button Connect, ConfirmQuit, TestSound;
        public Slider Volume;
        public Toggle Fullscreen, ReducedMotion, TrainingCues;
        public TMP_Text VolumeLabel, DisplayNote, ConnectionStatus, HomeConnectionStatus;
    }
    public sealed class StartInterface : MonoBehaviour
    {
        [SerializeField] private FirstUseBindings view;
        [SerializeField] private PresentationShell shell;
        [SerializeField] private MenuPreferences preferences;
        [SerializeField, Range(0, .2f)] private float fadeDuration = .12f;
        private CanvasGroup fading;
        private RectTransform warning;
        private Vector2 warningPosition, warningSize;
        public FirstUseBindings Bindings => view;
        public FirstUsePanel Panel { get; private set; }
        public float CurrentPanelAlpha => fading == null ? 1 : fading.alpha;
        public void ConfigureBindings(FirstUseBindings bindings) => view = bindings;
        public void ConfigureScene(PresentationShell value, MenuPreferences settings) { shell = value; preferences = settings; }

        private void Awake()
        {
            warning = shell.Bindings.ErrorBanner.GetComponent<RectTransform>();
            warningPosition = warning.anchoredPosition; warningSize = warning.sizeDelta;
            view.Controllers.onClick.AddListener(() => Open(FirstUsePanel.Controllers));
            view.Help.onClick.AddListener(() => Open(FirstUsePanel.Help));
            view.Settings.onClick.AddListener(() => Open(FirstUsePanel.Settings));
            view.Quit.onClick.AddListener(() => Open(FirstUsePanel.Quit));
            // The shell owns mode changes for Play and Connected; this component owns subpanels.
            view.Connected.onClick.AddListener(() => Open(FirstUsePanel.Connected));
            foreach (var button in view.Back) button.onClick.AddListener(Back);
            foreach (var button in view.LocalPreview) button.onClick.AddListener(StartLocalPreview);
            view.Connect.onClick.AddListener(() => { shell.SetSessionMode(SessionMode.ConnectedSession); Open(FirstUsePanel.Connected); });
            view.ConfirmQuit.onClick.AddListener(Quit);
            view.Volume.onValueChanged.AddListener(preferences.SetVolume);
            view.Fullscreen.onValueChanged.AddListener(preferences.SetFullscreen);
            view.ReducedMotion.onValueChanged.AddListener(preferences.SetReducedMotion);
            view.TrainingCues.onValueChanged.AddListener(preferences.SetTrainingCues);
            view.TestSound.onClick.AddListener(preferences.PlayTestSound);
            foreach (var button in GetComponentsInChildren<Button>(true))
                if (button != view.TestSound) button.onClick.AddListener(preferences.PlayTestSound);
            shell.BackAtStartRequested += Back;
            preferences.Changed += RefreshSettings;
            RefreshSettings();
        }
        private void OnEnable()
        {
            if (warning != null) { warning.anchoredPosition = new Vector2(48, -1008); warning.sizeDelta = new Vector2(1824, 56); }
            if (shell != null && preferences != null) Open(FirstUsePanel.Home, false);
        }
        private void OnDisable()
        {
            if (warning != null) { warning.anchoredPosition = warningPosition; warning.sizeDelta = warningSize; }
        }
        private void Update()
        {
            if (fading != null && fading.alpha < 1)
                fading.alpha = preferences.ReducedMotion || fadeDuration <= 0 ? 1 : Mathf.Min(1, fading.alpha + Time.unscaledDeltaTime / fadeDuration);
            RefreshConnection();
        }
        public void Open(FirstUsePanel panel, bool animate = true)
        {
            Panel = panel;
            for (int i = 0; i < view.Panels.Length; i++) view.Panels[i].SetActive(i == (int)panel);
            fading = view.Panels[(int)panel].GetComponent<CanvasGroup>();
            fading.alpha = animate && !preferences.ReducedMotion && fadeDuration > 0 ? .25f : 1;
            fading.interactable = true; fading.blocksRaycasts = true;
            EventSystem.current.SetSelectedGameObject(view.Defaults[(int)panel].gameObject);
            RefreshSettings(); RefreshConnection();
        }
        public void Back()
        {
            if (!isActiveAndEnabled || shell.Screen != ShellScreen.Start) return;
            if (Panel == FirstUsePanel.Home) { Open(FirstUsePanel.Quit); return; }
            if (shell.Mode == SessionMode.ConnectedSession) shell.SetSessionMode(SessionMode.LocalPreview);
            Open(FirstUsePanel.Home);
        }
        public void StartLocalPreview()
        {
            shell.SetSessionMode(SessionMode.LocalPreview); shell.ShowScreen(ShellScreen.Lobby);
        }
        private void RefreshSettings()
        {
            view.Volume.SetValueWithoutNotify(preferences.Volume);
            view.VolumeLabel.text = "Master volume   " + Mathf.RoundToInt(preferences.Volume * 100) + "%";
            view.Fullscreen.SetIsOnWithoutNotify(preferences.Fullscreen); view.Fullscreen.interactable = preferences.CanChangeDisplay;
            view.DisplayNote.text = preferences.CanChangeDisplay ? "Borderless fullscreen or 1280 x 720 window. Applied immediately." :
                "Display mode applies in the built desktop player. The Editor Game view is unchanged.";
            view.ReducedMotion.SetIsOnWithoutNotify(preferences.ReducedMotion);
            view.TrainingCues.SetIsOnWithoutNotify(preferences.TrainingCues);
            if (preferences.ReducedMotion && fading != null) fading.alpha = 1;
        }
        private void RefreshConnection()
        {
            string state = shell.ConnectedAvailability;
            view.HomeConnectionStatus.text = state;
            view.ConnectionStatus.text = state + "\n\n" + (shell.HasConnectedProvider ?
                "A state adapter does not establish controller pairing, tracking or calibration support." :
                "This copy has no live state adapter. No hardware is connected by this menu. Local Preview remains available.");
            view.Connect.interactable = shell.HasConnectedProvider;
        }
        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
        private void OnDestroy()
        {
            if (shell != null) shell.BackAtStartRequested -= Back;
            if (preferences != null) preferences.Changed -= RefreshSettings;
        }
    }
}
