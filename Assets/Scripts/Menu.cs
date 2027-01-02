using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnityRoom
{
    /// <summary>
    /// Esc menu. Pauses the game and frees the mouse. Player reads IsOpen (ignore input) and
    /// MouseSpeed (multiply look by it).
    /// </summary>
    public class Menu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        static float speed = -1;
        public static float MouseSpeed
        {
            get { if (speed < 0) speed = PlayerPrefs.GetFloat("room.mouse", 1f); return speed; }
            private set { speed = Mathf.Clamp(Mathf.Round(value * 10) / 10f, .2f, 3f); PlayerPrefs.SetFloat("room.mouse", speed); }
        }

        GameObject root;
        Text title, resume, quality, mouse, sound, language, quit;
        static bool High => PlayerPrefs.GetInt("room.high", 1) == 1;
        static bool SoundOn => PlayerPrefs.GetInt("room.sound", 1) == 1;

        void Start()
        {
            Apply();
            var canvas = Hud.Canvas(transform, "Menu", 20);
            root = canvas.gameObject;
            var shade = Hud.Box(canvas, "Shade", new Color(0, .03f, .02f, .55f), null);
            shade.raycastTarget = true;
            Hud.Stretch(shade.rectTransform, Vector2.zero, Vector2.zero);

            var panel = Hud.Panel(canvas, "Panel", new Vector2(.5f, .5f), new Vector2(520, 612)).transform;
            title = Hud.Label(panel, 44, TextAnchor.MiddleCenter);
            Row(title.rectTransform, 28, 64, 40);

            resume = Button(panel, 112, 40, 440, () => Show(false));
            quality = Button(panel, 188, 40, 440, () => { PlayerPrefs.SetInt("room.high", High ? 0 : 1); Apply(); Refresh(); });
            mouse = Button(panel, 264, 116, 288, null);
            Button(panel, 264, 40, 68, () => { MouseSpeed -= .2f; Refresh(); }).text = "−";
            Button(panel, 264, 412, 68, () => { MouseSpeed += .2f; Refresh(); }).text = "+";
            sound = Button(panel, 340, 40, 440, () => { PlayerPrefs.SetInt("room.sound", SoundOn ? 0 : 1); Apply(); Refresh(); });
            language = Button(panel, 416, 40, 440, () => { Strings.Arabic = !Strings.Arabic; Refresh(); });
            quit = Button(panel, 508, 40, 440, () => { PlayerPrefs.Save(); Application.Quit(); });

            Refresh();
            root.SetActive(false);
        }

        static void Row(RectTransform r, float top, float height, float left, float width = 440)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(left, -top);
            r.sizeDelta = new Vector2(width, height);
        }

        // onClick null = a plain label plate
        static Text Button(Transform parent, float top, float left, float width, Action onClick)
        {
            var plate = Hud.Panel(parent, "Button", Vector2.zero, Vector2.zero).GetComponent<Image>();
            plate.color = new Color(.12f, .27f, .21f, 1f);
            Row(plate.rectTransform, top, 60, left, width);
            if (onClick != null)
            {
                plate.raycastTarget = true;
                var b = plate.gameObject.AddComponent<Button>();
                b.targetGraphic = plate;
                var c = b.colors;
                c.highlightedColor = c.selectedColor = new Color(1.5f, 1.4f, 1.15f, 1);
                c.pressedColor = new Color(.8f, .8f, .8f, 1);
                b.colors = c;
                b.onClick.AddListener(() => onClick());
            }
            return Hud.Label(plate.transform, 28, TextAnchor.MiddleCenter);
        }

        void Refresh()
        {
            title.text = Strings.Show(Strings.T("Paused", "توقف مؤقت"));
            resume.text = Strings.Show(Strings.T("Resume", "متابعة"));
            quality.text = Strings.Show(Strings.T("Quality: ", "الجودة: ") +
                           (High ? Strings.T("High", "عالية") : Strings.T("Normal", "عادية")));
            mouse.text = Strings.Show(Strings.T("Mouse speed ", "سرعة الفأرة ") + MouseSpeed.ToString("0.0"));
            sound.text = Strings.Show(Strings.T("Sound: ", "الصوت: ") +
                         (SoundOn ? Strings.T("On", "يعمل") : Strings.T("Off", "متوقف")));
            language.text = Strings.Show(Strings.Arabic ? "English" : "العربية");
            quit.text = Strings.Show(Strings.T("Quit", "خروج"));
        }

        static void Apply()
        {
            AudioListener.volume = SoundOn ? 1 : 0;
            var names = QualitySettings.names;
            int level = Array.IndexOf(names, High ? "High" : "Normal");
            if (level < 0) level = High ? names.Length - 1 : 0;
            QualitySettings.SetQualityLevel(level, true);
        }

        void Show(bool open)
        {
            IsOpen = open;
            root.SetActive(open);
            Hud.Aim(!open);
            Time.timeScale = open ? 0 : 1;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
            if (open) Refresh();
            else PlayerPrefs.Save();
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (root != null && keys != null && keys.escapeKey.wasPressedThisFrame) Show(!IsOpen);
        }

        void OnDestroy()
        {
            if (IsOpen) Time.timeScale = 1;
            IsOpen = false;
        }
    }
}
