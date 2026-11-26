using UnityEngine;

namespace TowerTrials
{
    // Original, softly voiced music and UI cues. Nothing streams or downloads in a player.
    public sealed class GameAudio : MonoBehaviour
    {
        private static GameAudio instance;
        private AudioSource music, ui;
        private AudioClip click;
        public static void Ensure()
        {
            if (!Application.isPlaying || instance != null) return;
            var root = new GameObject("GameAudio");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<GameAudio>();
        }
        private void Awake()
        {
            music = gameObject.AddComponent<AudioSource>();
            ui = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = ui.playOnAwake = false;
            music.spatialBlend = ui.spatialBlend = 0;
            music.loop = true;
            click = CreateClick();
            music.clip = Resources.Load<AudioClip>("Music/KeepAtDawn");
            music.volume = 0;
            music.Play();
        }
        private void Update()
        {
            float target = GamePreferences.Music ? 0.16f : 0;
            music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime * 0.3f);
        }
        public static void Click()
        {
            Ensure();
            if (instance != null && GamePreferences.Sound) instance.ui.PlayOneShot(instance.click, 0.16f);
        }
        private static AudioClip CreateClick()
        {
            const int rate = 22050;
            var data = new float[2205];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / rate;
                data[i] = Mathf.Sin(t * 880 * Mathf.PI * 2) * Mathf.Exp(-t * 55) * Mathf.Min(1, t / 0.004f);
            }
            var clip = AudioClip.Create("Original_Confirm", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
        private void OnApplicationPause(bool paused) { AudioListener.pause = paused; }
        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (click != null) Destroy(click);
        }
    }
}
