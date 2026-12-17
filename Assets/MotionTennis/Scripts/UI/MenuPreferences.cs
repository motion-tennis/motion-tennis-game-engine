using System;
using UnityEngine;

namespace MotionTennis.Presentation
{
    [DefaultExecutionOrder(-150)]
    public sealed class MenuPreferences : MonoBehaviour
    {
        private const string Prefix = "MotionTennis.Presentation.";
        private AudioSource source;
        private AudioClip click;
        public float Volume { get; private set; }
        public bool ReducedMotion { get; private set; }
        public bool TrainingCues { get; private set; }
        public bool Fullscreen { get; private set; }
        public event Action Changed;
        public bool CanChangeDisplay => !Application.isEditor;

        private void Awake()
        {
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Volume", .7f));
            ReducedMotion = PlayerPrefs.GetInt(Prefix + "ReducedMotion", 0) != 0;
            TrainingCues = PlayerPrefs.GetInt(Prefix + "TrainingCues", 1) != 0;
            Fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", Screen.fullScreen ? 1 : 0) != 0;
            AudioListener.volume = Volume;
            if (CanChangeDisplay && PlayerPrefs.HasKey(Prefix + "Fullscreen")) ApplyDisplay();
            source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 0;
            source.volume = .45f;
            const int samples = 2880, rate = 48000;
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
                data[i] = .22f * Mathf.Sin(i * 2 * Mathf.PI * 880 / rate) * Mathf.Pow(1 - (float)i / samples, 3);
            click = AudioClip.Create("Motion Tennis menu tone", samples, 1, rate, false); click.SetData(data, 0);
        }
        public void SetVolume(float value) { Volume = Mathf.Clamp01(value); AudioListener.volume = Volume; PlayerPrefs.SetFloat(Prefix + "Volume", Volume); Save(); }
        public void SetReducedMotion(bool value) { ReducedMotion = value; PlayerPrefs.SetInt(Prefix + "ReducedMotion", value ? 1 : 0); Save(); }
        public void SetTrainingCues(bool value) { TrainingCues = value; PlayerPrefs.SetInt(Prefix + "TrainingCues", value ? 1 : 0); Save(); }
        public void SetFullscreen(bool value)
        {
            if (!CanChangeDisplay) return;
            Fullscreen = value; ApplyDisplay(); PlayerPrefs.SetInt(Prefix + "Fullscreen", value ? 1 : 0); Save();
        }
        private void ApplyDisplay()
        {
            if (Fullscreen) Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(Mathf.Min(1280, Screen.currentResolution.width), Mathf.Min(720, Screen.currentResolution.height), FullScreenMode.Windowed);
        }
        private void Save() { PlayerPrefs.Save(); Changed?.Invoke(); }
        public void PlayTestSound() { if (source != null && click != null) source.PlayOneShot(click); }
        private void OnDestroy() { if (click != null) Destroy(click); }
    }
}
