using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace MotionTennis.Presentation
{
    [DisallowMultipleComponent]
    public sealed class PresentationInputRouter : MonoBehaviour
    {
        private InputActionAsset actions;
        private InputActionMap ui;
        private InputActionMap gameplay;
        private InputAction[] swings;
        private readonly bool[] armed = new bool[4];
        private readonly List<InputActionReference> references = new List<InputActionReference>();
        private InputSystemUIInputModule module;
        private bool requestedGameplay;
        private bool contextInitialized;
        private int enableAfterFrame;
        public bool GameplayEnabled => gameplay != null && gameplay.enabled;
        public InputActionAsset Actions => actions;
        public event Action<PlayerSlot> SwingRequested;
        public event Action<PlayerSlot, double, bool> PreviewKeyboardEdge;
        public event Action BackRequested;

        public void Initialize(InputActionAsset source, InputSystemUIInputModule inputModule)
        {
            if (actions != null) return;
            actions = Instantiate(source);
            actions.name = "MotionTennis Runtime Input";
            ui = actions.FindActionMap("UI", true);
            gameplay = actions.FindActionMap("Gameplay", true);
            module = inputModule;
            module.UnassignActions();
            module.actionsAsset = actions;
            module.move = Reference("UI/Navigate");
            module.submit = Reference("UI/Submit");
            module.cancel = Reference("UI/Cancel");
            module.point = Reference("UI/Point");
            module.leftClick = Reference("UI/Click");
            module.scrollWheel = Reference("UI/ScrollWheel");
            swings = new InputAction[4];
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                swings[i] = gameplay.FindAction("Swing" + (PlayerSlot)(i + 1), true);
                swings[i].wantsInitialStateCheck = true;
                swings[i].performed += context =>
                {
                    if (!requestedGameplay || !armed[index] || Time.frameCount <= enableAfterFrame) return;
                    armed[index] = false;
                    if (context.control.device is Keyboard)
                        PreviewKeyboardEdge?.Invoke((PlayerSlot)(index + 1), context.time, true);
                    SwingRequested?.Invoke((PlayerSlot)(index + 1));
                };
                swings[i].canceled += context =>
                {
                    // Rearm on the timestamped release, including a second press in this input update.
                    if (!requestedGameplay || Time.frameCount <= enableAfterFrame) return;
                    armed[index] = true;
                    if (context.control.device is Keyboard)
                        PreviewKeyboardEdge?.Invoke((PlayerSlot)(index + 1), context.time, false);
                };
            }
            gameplay.FindAction("Back", true).performed += _ => BackRequested?.Invoke();
            ui.FindAction("Cancel", true).performed += _ => BackRequested?.Invoke();
            SetGameplayContext(false);
        }

        private InputActionReference Reference(string name)
        {
            var reference = InputActionReference.Create(actions.FindAction(name, true));
            references.Add(reference);
            return reference;
        }

        public void SetGameplayContext(bool enabled)
        {
            // Dynamic preview samples must not repeatedly restart the held-confirm release barrier.
            if (contextInitialized && requestedGameplay == enabled) return;
            contextInitialized = true;
            requestedGameplay = enabled;
            if (gameplay == null) return;
            gameplay.Disable();
            Array.Clear(armed, 0, armed.Length);
            ui.Enable();
            // Pointer UI remains usable. Submit/navigation cannot share a press with a swing.
            if (enabled)
            {
                ui.FindAction("Navigate").Disable();
                ui.FindAction("Submit").Disable();
                ui.FindAction("Cancel").Disable();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            }
            enableAfterFrame = Time.frameCount + 1;
        }

        private void Update()
        {
            if (!requestedGameplay || gameplay == null || Time.frameCount <= enableAfterFrame) return;
            if (!gameplay.enabled) { gameplay.Enable(); return; }
            // A held menu-confirm button must be released before its first gameplay press.
            for (int i = 0; i < swings.Length; i++)
                if (!swings[i].IsPressed()) armed[i] = true;
        }

        private void OnDisable()
        {
            contextInitialized = false;
            requestedGameplay = false;
            if (actions != null) actions.Disable();
        }

        private void OnDestroy()
        {
            if (module != null) module.UnassignActions();
            foreach (var reference in references) if (reference != null) Destroy(reference);
            if (actions != null) Destroy(actions);
        }
    }
}
