using System.Collections;
using UnityEngine;
using ChernobylVR.Core;

namespace ChernobylVR.Audio
{
    /// <summary>
    /// Generuje proceduralne efekty dźwiękowe oraz steruje alarmem świetlno-dźwiękowym
    /// w trakcie testu reaktora, komunikatów i sekwencji eksplozji.
    /// </summary>
    public class ReactorAudioFeedback : MonoBehaviour
    {
        public static ReactorAudioFeedback Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioSource _alarmSource;

        private AudioClip _stepClip;
        private AudioClip _errorClip;
        private AudioClip _beepClip;
        private AudioClip _victoryClip;
        private AudioClip _explosionClip;

        private float _alarmTimer;
        private Light _explosionFlashLight;

        private void Awake()
        {
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.55f;

            _alarmSource = gameObject.AddComponent<AudioSource>();
            _alarmSource.playOnAwake = false;
            _alarmSource.spatialBlend = 0f;
            _alarmSource.volume = 0.35f;

            GenerateClips();
        }

        private void OnEnable()
        {
            ReactorProcedureManager.OnStepAdvanced += HandleStepAdvanced;
            ReactorProcedureManager.OnNoticeTriggered += HandleNotice;
        }

        private void OnDisable()
        {
            ReactorProcedureManager.OnStepAdvanced -= HandleStepAdvanced;
            ReactorProcedureManager.OnNoticeTriggered -= HandleNotice;
        }

        private void HandleStepAdvanced(ReactorProcedureManager.ProcedureStep _)
        {
            PlayStepComplete();
        }

        private void HandleNotice(string _)
        {
            PlayErrorBuzz();
        }

        private void Update()
        {
            if (GameFlowManager.Instance != null && GameFlowManager.Instance.IsGameEnded) return;
            var core = ReactorCore.Instance;
            if (core == null || !core.IsRunning || !core.IsHazardChecksEnabled) return;

            if (core.OutOfNormCount > 0 || core.Instability > 0.2f)
            {
                _alarmTimer -= Time.deltaTime;
                if (_alarmTimer <= 0f)
                {
                    if (_beepClip != null)
                    {
                        float pitch = Mathf.Lerp(1.0f, 1.38f, core.Instability);
                        _alarmSource.pitch = pitch;
                        _alarmSource.volume = Mathf.Lerp(0.18f, 0.45f, core.Instability);
                        _alarmSource.PlayOneShot(_beepClip);
                    }
                    _alarmTimer = Mathf.Lerp(1.35f, 0.38f, core.Instability);
                }
            }
            else
            {
                _alarmTimer = 0.25f;
            }
        }

        public void PlayStepComplete()
        {
            if (_sfxSource != null && _stepClip != null)
            {
                _sfxSource.pitch = 1f;
                _sfxSource.PlayOneShot(_stepClip, 0.7f);
            }
        }

        public void PlayErrorBuzz()
        {
            if (_sfxSource != null && _errorClip != null)
            {
                _sfxSource.pitch = 1f;
                _sfxSource.PlayOneShot(_errorClip, 0.65f);
            }
        }

        public void PlayVictoryFanfare()
        {
            if (_sfxSource != null && _victoryClip != null)
            {
                _sfxSource.pitch = 1f;
                _sfxSource.PlayOneShot(_victoryClip, 0.8f);
            }
        }

        public void PlayExplosionSequence()
        {
            if (_sfxSource != null && _explosionClip != null)
            {
                _sfxSource.pitch = 1f;
                _sfxSource.PlayOneShot(_explosionClip, 1.0f);
            }

            StartCoroutine(ExplosionFlashRoutine());
        }

        private IEnumerator ExplosionFlashRoutine()
        {
            if (_explosionFlashLight == null)
            {
                GameObject lightGo = new GameObject("ExplosionAlarmLight");
                lightGo.transform.position = new Vector3(0f, 2.2f, -7.8f);
                _explosionFlashLight = lightGo.AddComponent<Light>();
                _explosionFlashLight.type = LightType.Point;
                _explosionFlashLight.range = 20f;
                _explosionFlashLight.shadows = LightShadows.None;
            }

            _explosionFlashLight.enabled = true;
            _explosionFlashLight.color = new Color(1f, 0.65f, 0.25f);
            _explosionFlashLight.intensity = 14f;

            float t = 0f;
            while (t < 1.8f)
            {
                t += Time.deltaTime;
                if (t < 0.35f)
                {
                    _explosionFlashLight.color = Color.Lerp(new Color(1f, 0.8f, 0.4f), Color.red, t / 0.35f);
                    _explosionFlashLight.intensity = Mathf.Lerp(14f, 4f, t / 0.35f);
                }
                else
                {
                    float pulse = Mathf.PingPong((t - 0.35f) * 6f, 1f);
                    _explosionFlashLight.color = new Color(1f, 0.1f, 0.05f);
                    _explosionFlashLight.intensity = Mathf.Lerp(0.5f, 6.5f, pulse);
                }
                yield return null;
            }
        }

        private void GenerateClips()
        {
            const int sr = 22050;

            // 1. Krok zaliczony (podwójny dzwonek przekaźnika)
            _stepClip = BuildToneClip("StepComplete", sr, 0.32f, (t) =>
            {
                float f = t < 0.14f ? 660f : 880f;
                float env = t < 0.14f ? Mathf.Exp(-t * 14f) : Mathf.Exp(-(t - 0.14f) * 14f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.45f;
            });

            // 2. Błąd / zablokowane AZ-5
            _errorClip = BuildToneClip("ErrorBuzz", sr, 0.26f, (t) =>
            {
                float wave = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 150f * t));
                float env = Mathf.Clamp01(1f - t / 0.26f);
                return wave * env * 0.28f;
            });

            // 3. Pip ostrzegawczy
            _beepClip = BuildToneClip("WarningBeep", sr, 0.12f, (t) =>
            {
                float env = Mathf.Sin(Mathf.PI * (t / 0.12f));
                return Mathf.Sin(2f * Mathf.PI * 1050f * t) * env * 0.4f;
            });

            // 4. Fanfara zwycięstwa
            _victoryClip = BuildToneClip("VictoryFanfare", sr, 0.9f, (t) =>
            {
                float f = t < 0.2f ? 523.25f : (t < 0.4f ? 659.25f : 783.99f);
                float localT = t < 0.2f ? t : (t < 0.4f ? t - 0.2f : t - 0.4f);
                float env = Mathf.Exp(-localT * 4.5f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)) * env * 0.38f;
            });

            // 5. Eksplozja reaktora
            var rng = new System.Random(1986);
            _explosionClip = BuildToneClip("ReactorExplosion", sr, 1.9f, (t) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float rumble = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 28f, t / 1.9f) * t);
                float env = Mathf.Exp(-t * 1.9f);
                float impact = t < 0.08f ? 1.2f : 1.0f;
                return Mathf.Clamp((noise * 0.65f + rumble * 0.7f) * env * impact, -1f, 1f);
            });
        }

        private static AudioClip BuildToneClip(string clipName, int sampleRate, float duration, System.Func<float, float> sampleFunc)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                data[i] = Mathf.Clamp(sampleFunc((float)i / sampleRate), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
