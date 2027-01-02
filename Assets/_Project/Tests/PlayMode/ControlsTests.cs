using System.Collections;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>What the mouse buttons do, through the real input asset and a simulated mouse.</summary>
    public sealed class ControlsTests
    {
        private InputActionMap controls;
        private InputAction fire;
        private InputAction grapple;
        private Mouse mouse;
        private Keyboard keyboard;
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editor;

        [SetUp]
        public void AddMouse()
        {
            // An Editor without a window is never in focus, and would ignore the mouse.
            background = InputSystem.settings.backgroundBehavior;
            editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            controls = InputSystem.actions.FindActionMap("Player", throwIfNotFound: true);
            fire = controls.FindAction("Fire", throwIfNotFound: true);
            grapple = controls.FindAction("GrappleRight", throwIfNotFound: true);
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            controls.Enable();
        }

        [TearDown]
        public void RemoveMouse()
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            controls.Enable();
        }

        [UnityTest]
        public IEnumerator LeftMouseShootsAndRightMouseSwings()
        {
            yield return Hold(MouseButton.Left);
            Assert.That((fire.IsPressed(), grapple.IsPressed()), Is.EqualTo((true, false)));
            yield return Hold(MouseButton.Right);
            Assert.That((fire.IsPressed(), grapple.IsPressed()), Is.EqualTo((false, true)));
        }

        [UnityTest]
        public IEnumerator QDashesLeftAndEDashesRight()
        {
            InputAction left = controls.FindAction("DashLeft", throwIfNotFound: true);
            InputAction right = controls.FindAction("DashRight", throwIfNotFound: true);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
            yield return null;
            Assert.That((left.IsPressed(), right.IsPressed()), Is.EqualTo((true, false)));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return null;
            Assert.That((left.IsPressed(), right.IsPressed()), Is.EqualTo((false, true)));
        }

        /// <summary>The menu switches the controls off, and a left click next to it closes it.</summary>
        [UnityTest]
        public IEnumerator TheClickThatClosesTheMenu_DoesNotShoot()
        {
            controls.Disable();
            yield return Hold(MouseButton.Left);
            controls.Enable();
            bool pressed = false;
            for (int i = 0; i < 3; i++)
            {
                yield return Hold(MouseButton.Left);
                pressed |= fire.IsPressed() || fire.WasPressedThisFrame();
            }

            Assert.That(pressed, Is.False);
            yield return Hold(null);
            yield return Hold(MouseButton.Left);
            Assert.That(fire.IsPressed(), Is.True, "The next click has to shoot.");
        }

        /// <summary>Also moves the mouse, because people do that while they click.</summary>
        private IEnumerator Hold(MouseButton? button)
        {
            var state = new MouseState { delta = UnityEngine.Vector2.one };
            InputSystem.QueueStateEvent(mouse, button.HasValue ? state.WithButton(button.Value) : state);
            yield return null;
        }
    }
}
