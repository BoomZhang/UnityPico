using UnityEngine;

namespace SolarWanderer
{
    /// <summary>程序化音频：舰桥环境音与 UI 提示音，不依赖外部音频资源。</summary>
    public class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        const int SampleRate = 22050;
        AudioSource _ambient;
        AudioSource _ui;
        AudioClip _click, _lock, _scan, _warp, _collide;

        void Awake()
        {
            Instance = this;
            _ambient = gameObject.AddComponent<AudioSource>();
            _ambient.loop = true;
            _ambient.spatialBlend = 0f;
            _ambient.volume = 0.24f;
            _ambient.clip = BuildAmbient();

            _ui = gameObject.AddComponent<AudioSource>();
            _ui.loop = false;
            _ui.spatialBlend = 0f;
            _ui.volume = 0.5f;

            _click = BuildTone("click", 0.07f, 1300f, 0.35f, 1500f);
            _lock = BuildTwoTone("lock", 0.18f, 660f, 990f);
            _scan = BuildArpeggio("scan", new[] { 587f, 784f, 988f, 1175f }, 0.09f);
            _warp = BuildSweep("warp", 1.2f, 90f, 780f);
            _collide = BuildTwoTone("collide", 0.22f, 180f, 90f);

            _ambient.Play();
            GameEvents.LockChanged += OnLockChanged;
            GameEvents.ScanCompleted += OnScan;
            GameEvents.WarpArrived += OnWarp;
        }

        void OnDestroy()
        {
            GameEvents.LockChanged -= OnLockChanged;
            GameEvents.ScanCompleted -= OnScan;
            GameEvents.WarpArrived -= OnWarp;
            if (Instance == this) Instance = null;
        }

        void OnLockChanged(CelestialBody body)
        {
            if (body != null) Play(_ui, _lock, 0.5f);
        }

        void OnScan(CelestialBody body) => Play(_ui, _scan, 0.55f);
        void OnWarp(CelestialBody body) => Play(_ui, _warp, 0.6f);

        public static void PlayClickStatic() => Instance?.Play(Instance._ui, Instance._click, 0.35f);
        public static void PlayLockStatic() { }
        public static void PlayScanStatic() { }
        public static void PlayWarpStatic() { }
        public static void PlayCollideStatic() => Instance?.Play(Instance._ui, Instance._collide, 0.5f);

        void Play(AudioSource source, AudioClip clip, float volume)
        {
            if (source == null || clip == null) return;
            source.PlayOneShot(clip, volume);
        }

        AudioClip BuildAmbient()
        {
            int length = SampleRate * 12;
            var data = new float[length];
            var rng = new System.Random(7);
            float filtered = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float lfo = 0.75f + 0.25f * Mathf.Sin(t * 0.35f * Mathf.PI * 2f);
                float lfo2 = 0.6f + 0.4f * Mathf.Sin(t * 0.11f * Mathf.PI * 2f + 1.3f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                filtered += (noise - filtered) * 0.012f;

                float v =
                    Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.18f +
                    Mathf.Sin(2f * Mathf.PI * 82.5f * t + Mathf.Sin(t * 0.13f)) * 0.1f * lfo +
                    Mathf.Sin(2f * Mathf.PI * 110f * t * 0.5f) * 0.07f * lfo2 +
                    Mathf.Sin(2f * Mathf.PI * 164f * t) * 0.03f * lfo2 +
                    filtered * 0.5f;
                data[i] = v * 0.55f;
            }
            var clip = AudioClip.Create("bridge_ambient", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip BuildTone(string name, float duration, float freq, float volume, float decayFreq)
        {
            int length = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * decayFreq);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * volume;
            }
            var clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip BuildTwoTone(string name, float duration, float f1, float f2)
        {
            int length = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[length];
            float half = duration * 0.45f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float freq = t < half ? f1 : f2;
                float env = Mathf.Clamp01(1f - t / duration) * 0.5f;
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env;
            }
            var clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip BuildArpeggio(string name, float[] notes, float noteLength)
        {
            int perNote = Mathf.CeilToInt(SampleRate * noteLength);
            int length = perNote * notes.Length;
            var data = new float[length];
            for (int n = 0; n < notes.Length; n++)
            {
                for (int i = 0; i < perNote; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Mathf.Exp(-t * 12f);
                    data[n * perNote + i] = Mathf.Sin(2f * Mathf.PI * notes[n] * t) * env * 0.4f;
                }
            }
            var clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip BuildSweep(string name, float duration, float f1, float f2)
        {
            int length = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[length];
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(f1, f2, u * u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(Mathf.PI * u);
                data[i] = Mathf.Sin(phase) * env * 0.4f;
            }
            var clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
