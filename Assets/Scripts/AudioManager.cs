using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    /// <summary>
    /// Small original procedural sound set. It keeps the vertical slice self-contained and offline.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private AudioSource effectsSource;
        private AudioSource musicSource;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private GraphicsSettingsData settings;
        private System.Random random = new System.Random(712);

        public void Initialize(GraphicsSettingsData ownerSettings)
        {
            settings = ownerSettings;
            effectsSource = gameObject.AddComponent<AudioSource>();
            effectsSource.playOnAwake = false;
            effectsSource.spatialBlend = 0f;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            CreateClips();
            SetVolumes(settings);
            musicSource.clip = clips["ambience"];
            musicSource.Play();
        }

        private void CreateClips()
        {
            clips.Add("pistol", CreateNoiseClip("Pistol Report", 0.18f, 0.75f, 180f));
            clips.Add("rifle", CreateNoiseClip("Rifle Report", 0.24f, 0.9f, 120f));
            clips.Add("shotgun", CreateNoiseClip("Shotgun Report", 0.34f, 1.0f, 85f));
            clips.Add("sniper", CreateNoiseClip("Sniper Report", 0.42f, 1.0f, 70f));
            clips.Add("reload", CreateNoiseClip("Reload Click", 0.12f, 0.25f, 620f));
            clips.Add("ui", CreateNoiseClip("Interface Tick", 0.07f, 0.16f, 840f));
            clips.Add("melee", CreateNoiseClip("Melee Whoosh", 0.16f, 0.22f, 260f));
            clips.Add("walker", CreateNoiseClip("Walker Vocal", 0.38f, 0.18f, 95f));
            clips.Add("runner", CreateNoiseClip("Runner Vocal", 0.25f, 0.16f, 190f));
            clips.Add("brute", CreateNoiseClip("Brute Vocal", 0.48f, 0.24f, 65f));
            clips.Add("screamer", CreateNoiseClip("Screamer Vocal", 0.55f, 0.22f, 420f));
            clips.Add("ambience", CreateAmbience());
        }

        private AudioClip CreateNoiseClip(string name, float duration, float amplitude, float toneFrequency)
        {
            const int sampleRate = 22050;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float time = (float)i / sampleRate;
                float envelope = Mathf.Exp(-time * (5.5f / Mathf.Max(0.05f, duration)));
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float tone = Mathf.Sin(2f * Mathf.PI * toneFrequency * time);
                samples[i] = (noise * 0.72f + tone * 0.28f) * amplitude * envelope;
            }
            AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private AudioClip CreateAmbience()
        {
            const int sampleRate = 22050;
            int sampleCount = sampleRate * 4;
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float time = (float)i / sampleRate;
                float wind = (float)(random.NextDouble() * 2.0 - 1.0) * 0.055f;
                float drone = Mathf.Sin(2f * Mathf.PI * 43f * time) * 0.025f;
                float pulse = Mathf.Sin(2f * Mathf.PI * 0.25f * time) * 0.012f;
                samples[i] = wind + drone + pulse;
            }
            AudioClip clip = AudioClip.Create("Sector Ambience", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void SetVolumes(GraphicsSettingsData ownerSettings)
        {
            settings = ownerSettings ?? settings;
            if (settings == null)
                return;
            AudioListener.volume = Mathf.Clamp01(settings.masterVolume);
            if (musicSource != null)
                musicSource.volume = Mathf.Clamp01(settings.musicVolume);
            if (effectsSource != null)
                effectsSource.volume = Mathf.Clamp01(settings.effectsVolume);
        }

        public void PlayWeapon(WeaponDefinition weapon)
        {
            if (weapon == null || effectsSource == null)
                return;
            string key = weapon.category == "Shotgun" ? "shotgun" : weapon.category == "Sniper rifle" ? "sniper" : weapon.category == "Pistol" ? "pistol" : "rifle";
            Play(key);
        }

        public void PlayReload()
        {
            Play("reload");
        }

        public void PlayUi()
        {
            Play("ui");
        }

        public void PlayMelee()
        {
            Play("melee");
        }

        private void Play(string key)
        {
            AudioClip clip;
            if (effectsSource != null && clips.TryGetValue(key, out clip))
                effectsSource.PlayOneShot(clip);
        }

        public void PlayEnemy(EnemyKind kind)
        {
            string key = kind == EnemyKind.Runner ? "runner" : kind == EnemyKind.Brute ? "brute" : kind == EnemyKind.Screamer ? "screamer" : "walker";
            AudioClip clip;
            if (clips.TryGetValue(key, out clip) && settings != null)
                AudioSource.PlayClipAtPoint(clip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, Mathf.Clamp01(settings.effectsVolume));
        }
    }
}
