using UnityEngine;

namespace ScrapCircuit.Core
{
    public static class ProceduralSfx
    {
        private const int SampleRate = 22050;
        private static AudioClip _scrapPickupClip;
        private static AudioClip _doorOpenClip;
        private static Material _sparkMaterial;

        public static void PlayScrapPickup(Vector3 worldPosition, float baseVolume = 0.65f)
        {
            PlayClipAtPoint(GetScrapPickupClip(), worldPosition, baseVolume);
        }

        public static void PlayDoorOpen(Vector3 worldPosition, float baseVolume = 0.7f)
        {
            PlayClipAtPoint(GetDoorOpenClip(), worldPosition, baseVolume);
        }

        public static void SpawnSparkBurst(Vector3 worldPosition, Color color, int count = 14)
        {
            var host = new GameObject("SparkBurstVfx");
            host.transform.position = worldPosition;

            ParticleSystem ps = host.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = color;
            main.gravityModifier = 0.65f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 4, 32)) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetSparkMaterial();
            }

            ps.Play();
            Object.Destroy(host, 0.65f);
        }

        public static AudioClip GetScrapPickupClip()
        {
            if (_scrapPickupClip != null)
            {
                return _scrapPickupClip;
            }

            float duration = 0.22f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 16f);
                float freq = t < 0.085f ? 880f : 1320f;
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f
                    + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.25f;
                data[i] = tone * env * 0.6f;
            }

            _scrapPickupClip = AudioClip.Create("SFX_ScrapPickup", samples, 1, SampleRate, false);
            _scrapPickupClip.SetData(data, 0);
            return _scrapPickupClip;
        }

        public static AudioClip GetDoorOpenClip()
        {
            if (_doorOpenClip != null)
            {
                return _doorOpenClip;
            }

            float duration = 0.34f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.02f);
                float decay = Mathf.Clamp01(1f - (t / duration));
                float latchClick = t < 0.03f ? Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.5f : 0f;
                float slideFreq = Mathf.Lerp(110f, 185f, t / duration);
                float rumble = Mathf.Sin(2f * Mathf.PI * slideFreq * t) * 0.45f
                    + Mathf.Sin(2f * Mathf.PI * (slideFreq * 0.5f) * t) * 0.3f;
                data[i] = (latchClick + rumble) * attack * decay * 0.65f;
            }

            _doorOpenClip = AudioClip.Create("SFX_DoorOpen", samples, 1, SampleRate, false);
            _doorOpenClip.SetData(data, 0);
            return _doorOpenClip;
        }

        private static Material GetSparkMaterial()
        {
            if (_sparkMaterial != null)
            {
                return _sparkMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            _sparkMaterial = new Material(shader);
            return _sparkMaterial;
        }

        private static void PlayClipAtPoint(AudioClip clip, Vector3 worldPosition, float baseVolume)
        {
            if (clip == null)
            {
                return;
            }

            float volume = Mathf.Clamp01(baseVolume * AudioVolumeSettings.GetChannelMultiplier(AudioChannel.Player));
            if (volume <= 0.001f)
            {
                return;
            }

            var host = new GameObject("OneShotSfx");
            host.transform.position = worldPosition;
            AudioSource src = host.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            src.Play();
            Object.Destroy(host, clip.length + 0.05f);
        }
    }
}
