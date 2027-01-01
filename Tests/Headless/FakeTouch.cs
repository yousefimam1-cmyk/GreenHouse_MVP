// Stand-ins for the phone parts of Unity (touch screen, on-screen keyboard, battery, virtual keyboard device).
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public enum BatteryStatus { Unknown, Charging, Discharging, NotCharging, Full }
    public static class SleepTimeout { public const int NeverSleep = -1, SystemSetting = -2; }
    public static class Handheld { public static int Buzzes; public static void Vibrate() { Buzzes++; } }
    public enum TouchScreenKeyboardType { Default, ASCIICapable, NumbersAndPunctuation }
    public class TouchScreenKeyboard
    {
        public enum Status { Visible, Done, Canceled, LostFocus }
        public static bool isSupported; public static TouchScreenKeyboard Last;
        public string text; public Status status;
        public static TouchScreenKeyboard Open(string text, TouchScreenKeyboardType type, bool autocorrection, bool multiline, bool secure, bool alert, string textPlaceholder, int characterLimit)
            => Last = new TouchScreenKeyboard { text = text };
    }
}
namespace UnityEngine.InputSystem
{
    public enum TouchPhase { None, Began, Moved, Ended, Canceled, Stationary }
    public class AccelerationControl { public Vector3 value; public Vector3 ReadValue() => value; }
    public class Accelerometer : InputDevice { public static Accelerometer current; public AccelerationControl acceleration = new AccelerationControl(); public bool on; }
    public static partial class InputSystem
    {
        static Keyboard queuedOn; static LowLevel.KeyboardState queued; static bool has;
        public static int Sent;
        public static T AddDevice<T>() where T : new()
        {
            var d = new T();
            if (d is Keyboard kb) { foreach (var f in typeof(Keyboard).GetFields()) if (f.FieldType == typeof(KeyControl)) f.SetValue(kb, new KeyControl()); }
            return d;
        }
        public static void EnableDevice(InputDevice d) { if (d is Accelerometer a) a.on = true; }
        public static void DisableDevice(InputDevice d) { if (d is Accelerometer a) a.on = false; }
        public static void QueueStateEvent(Keyboard device, LowLevel.KeyboardState state) { queuedOn = device; queued = state; has = true; Sent++; }
        /// <summary>Fake: what Unity does before each frame. Call before FakeEngine.Tick.</summary>
        public static void FakeUpdate(Keyboard device)
        {
            if (device == null) return;
            foreach (var f in typeof(Keyboard).GetFields()) if (f.FieldType == typeof(KeyControl) && f.GetValue(device) is KeyControl k) k.wasPressedThisFrame = false;
            if (!has || queuedOn != device) return;
            has = false; Keyboard.current = device;
            bool any = false;
            foreach (var f in typeof(Keyboard).GetFields())
            {
                if (f.FieldType != typeof(KeyControl) || f.Name == "anyKey" || !(f.GetValue(device) is KeyControl k)) continue;
                string n = f.Name.Substring(0, f.Name.Length - 3);
                bool down = Enum.TryParse(n, true, out Key key) && Array.IndexOf(queued.keys, key) >= 0;
                k.wasPressedThisFrame = down && !k.isPressed; k.isPressed = down; any |= k.wasPressedThisFrame;
            }
            if (device.anyKey != null) device.anyKey.wasPressedThisFrame = any;
        }
    }
}
namespace UnityEngine.InputSystem.LowLevel { public struct KeyboardState { public Key[] keys; public KeyboardState(params Key[] pressedKeys) { keys = pressedKeys; } } }
namespace UnityEngine.InputSystem.EnhancedTouch
{
    public struct Touch { public int touchId; public Vector2 screenPosition; public TouchPhase phase; static readonly List<Touch> none = new List<Touch>(); public static IReadOnlyList<Touch> activeTouches => none; }
    public static class EnhancedTouchSupport { public static void Enable() { } }
    public static class TouchSimulation { public static void Enable() { } }
}
