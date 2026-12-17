using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MotionTennis.Presentation.Tests
{
    public sealed class StartInterfaceTests
    {
        private PresentationShell shell;
        private StartInterface menu;
        private MenuPreferences preferences;
        private readonly string[] keys = { "Volume", "ReducedMotion", "TrainingCues", "Fullscreen" };
        private readonly Dictionary<string, float> saved = new Dictionary<string, float>();
        private float oldVolume;
        private const string Prefix = "MotionTennis.Presentation.";
        [UnitySetUp]
        public IEnumerator Load()
        {
            oldVolume = AudioListener.volume; saved.Clear();
            foreach (string key in keys)
                if (PlayerPrefs.HasKey(Prefix + key)) saved[key] = key == "Volume" ? PlayerPrefs.GetFloat(Prefix + key) : PlayerPrefs.GetInt(Prefix + key);
            yield return SceneManager.LoadSceneAsync("MotionTennisStart"); yield return null; yield return null;
            shell = Object.FindFirstObjectByType<PresentationShell>(); menu = Object.FindFirstObjectByType<StartInterface>(); preferences = Object.FindFirstObjectByType<MenuPreferences>();
        }
        [TearDown]
        public void RestorePreferences()
        {
            foreach (string key in keys)
            {
                if (!saved.ContainsKey(key)) PlayerPrefs.DeleteKey(Prefix + key);
                else if (key == "Volume") PlayerPrefs.SetFloat(Prefix + key, saved[key]);
                else PlayerPrefs.SetInt(Prefix + key, (int)saved[key]);
            }
            PlayerPrefs.Save(); AudioListener.volume = oldVolume;
        }

        [UnityTest]
        public IEnumerator KeyboardNavigationBackAndHeldConfirmReachLocalLobby()
        {
#if UNITY_EDITOR
            var oldInputSettings = InputSystem.settings;
            var testInputSettings = Object.Instantiate(oldInputSettings);
            testInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            testInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = testInputSettings;
#endif
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Start));
                Assert.That(menu.Panel, Is.EqualTo(FirstUsePanel.Home));
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(menu.Bindings.Play.gameObject));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.DownArrow)); yield return null; yield return null;
                Assert.That(shell.Input.Actions.FindAction("UI/Navigate").ReadValue<Vector2>(), Is.EqualTo(Vector2.down), "The synthetic keyboard must reach the real UI action map.");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(menu.Bindings.Controllers.gameObject));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter)); yield return null; yield return null;
                Assert.That(menu.Panel, Is.EqualTo(FirstUsePanel.Controllers));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); yield return null; yield return null;
                Assert.That(menu.Panel, Is.EqualTo(FirstUsePanel.Home));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter)); yield return null; yield return null;
                Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Lobby)); Assert.That(shell.Mode, Is.EqualTo(SessionMode.LocalPreview));
                Assert.That(shell.PreviewSwingCount, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
                InputSystem.settings = oldInputSettings;
                Object.Destroy(testInputSettings);
#endif
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PointerRaycastOpensPanelsAndEverySubpanelHasAWayBack()
        {
            var v = menu.Bindings; var canvas = Object.FindFirstObjectByType<Canvas>(); Canvas.ForceUpdateCanvases();
            var rect = v.Help.GetComponent<RectTransform>();
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0));
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.EqualTo(v.Help));
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(menu.Panel, Is.EqualTo(FirstUsePanel.Help));
            foreach (var panel in new[] { FirstUsePanel.Controllers, FirstUsePanel.Help, FirstUsePanel.Settings, FirstUsePanel.Connected, FirstUsePanel.Quit })
            {
                menu.Open(panel); Assert.That(v.Panels[(int)panel].activeSelf, Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(v.Defaults[(int)panel].gameObject));
                menu.Back(); Assert.That(menu.Panel, Is.EqualTo(FirstUsePanel.Home));
            }
            menu.Open(FirstUsePanel.Controllers); v.LocalPreview[0].onClick.Invoke(); yield return null; yield return null;
            Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Lobby));
        }

        [UnityTest]
        public IEnumerator MissingConnectedProviderFailsVisiblyAndLocalPreviewRecovers()
        {
            menu.Bindings.Connected.onClick.Invoke(); yield return null; yield return null;
            Assert.That(menu.Panel, Is.EqualTo(FirstUsePanel.Connected));
            Assert.That(shell.Mode, Is.EqualTo(SessionMode.ConnectedSession)); Assert.That(shell.LastFrame, Is.Null);
            Assert.That(menu.Bindings.ConnectionStatus.text, Does.Contain("Unavailable"));
            Assert.That(menu.Bindings.Connect.interactable, Is.False);
            Assert.That(shell.VisibleError, Does.Contain("no real state provider"));
            menu.Bindings.LocalPreview[2].onClick.Invoke(); yield return null; yield return null;
            Assert.That(shell.Screen, Is.EqualTo(ShellScreen.Lobby)); Assert.That(shell.Mode, Is.EqualTo(SessionMode.LocalPreview));
            Assert.That(shell.LastFrame, Is.Not.Null); Assert.That(shell.VisibleError, Is.Empty);
        }

        [UnityTest]
        public IEnumerator SettingsApplyPersistAndNeverHideEssentialWarnings()
        {
            menu.Open(FirstUsePanel.Settings); menu.Bindings.Volume.value = .24f;
            menu.Bindings.ReducedMotion.isOn = true; menu.Bindings.TrainingCues.isOn = false;
            Assert.That(AudioListener.volume, Is.EqualTo(.24f).Within(.001f));
            menu.Open(FirstUsePanel.Help); Assert.That(menu.CurrentPanelAlpha, Is.EqualTo(1));
            preferences.SetReducedMotion(false); menu.Open(FirstUsePanel.Settings); Assert.That(menu.CurrentPanelAlpha, Is.LessThan(1));
            yield return new WaitForSecondsRealtime(.2f); Assert.That(menu.CurrentPanelAlpha, Is.EqualTo(1));
            preferences.SetReducedMotion(true);
            Assert.That(menu.Bindings.Fullscreen.interactable, Is.False, "Editor display changes are explicitly unavailable.");
            yield return SceneManager.LoadSceneAsync("MotionTennisStart"); yield return null; yield return null;
            preferences = Object.FindFirstObjectByType<MenuPreferences>(); shell = Object.FindFirstObjectByType<PresentationShell>();
            Assert.That(preferences.Volume, Is.EqualTo(.24f).Within(.001f)); Assert.That(preferences.ReducedMotion, Is.True); Assert.That(preferences.TrainingCues, Is.False);
            var tips = Object.FindFirstObjectByType<TrainingCueVisibility>(); Assert.That(tips.Tips.All(x => !x.activeSelf), Is.True);
            shell.SelectFixture(MockFixture.Paused); yield return null; yield return null;
            Assert.That(shell.VisibleError, Does.Contain("Technical pause")); Assert.That(shell.Bindings.ErrorBanner.activeInHierarchy, Is.True);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
