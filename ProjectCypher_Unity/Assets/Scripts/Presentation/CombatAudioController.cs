using System.Collections.Generic;
using UnityEngine;
using ProjectCypher.Combat;

namespace ProjectCypher.Presentation
{
    /// <summary>
    /// Persistent user settings for audio, touch controls, and haptics stored in PlayerPrefs.
    /// </summary>
    public static class CypherSettings
    {
        private const string KeyMasterVol = "Cypher_MasterVol";
        private const string KeySfxVol = "Cypher_SfxVol";
        private const string KeyHaptics = "Cypher_Haptics";
        private const string KeyButtonScale = "Cypher_BtnScale";

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(KeyMasterVol, 0.9f);
            set { PlayerPrefs.SetFloat(KeyMasterVol, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static float SfxVolume
        {
            get => PlayerPrefs.GetFloat(KeySfxVol, 0.85f);
            set { PlayerPrefs.SetFloat(KeySfxVol, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static bool HapticsEnabled
        {
            get => PlayerPrefs.GetInt(KeyHaptics, 1) == 1;
            set { PlayerPrefs.SetInt(KeyHaptics, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static float TouchButtonScale
        {
            get => PlayerPrefs.GetFloat(KeyButtonScale, 1.0f);
            set { PlayerPrefs.SetFloat(KeyButtonScale, Mathf.Clamp(value, 0.75f, 1.35f)); PlayerPrefs.Save(); }
        }
    }

    /// <summary>
    /// Loads and plays the 21 extracted Shadow Fight 2 PCM WAV sound effects
    /// from Assets/Resources/SF2/sounds/ with pooled AudioSources and anti-spam cooldowns.
    /// </summary>
    public class CombatAudioController : MonoBehaviour
    {
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> _lastPlayedTime = new Dictionary<string, float>();
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private const int PoolSize = 8;
        private const float MinRepeatCooldown = 0.045f;

        private static readonly string[] SoundNames = new[]
        {
            "armor",
            "bodyfall1",
            "gong",
            "hit1",
            "hit2",
            "hit3",
            "m_pl_attack1",
            "m_pl_attack2",
            "m_pl_hit1",
            "m_pl_jump1",
            "super_hit1",
            "swish1",
            "swish2",
            "swish_nunchaku1",
            "swish_nunchaku2",
            "swish_nunchaku3",
            "swish_sword1",
            "swish_sword2",
            "swish_sword3",
            "sword_pierce",
            "win"
        };

        private void Awake()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"SfxChannel_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _pool.Add(src);
            }
            LoadClipsFromResources();
        }

        public void LoadClipsFromResources(string resourcePrefix = "SF2/sounds/")
        {
            foreach (string sName in SoundNames)
            {
                AudioClip clip = Resources.Load<AudioClip>(resourcePrefix + sName);
                if (clip != null)
                {
                    _clips[sName] = clip;
                }
            }
        }

        public void PlaySound(string key, float volumeScale = 1f, float pitchVariance = 0.05f)
        {
            if (string.IsNullOrEmpty(key) || !_clips.TryGetValue(key, out AudioClip clip) || clip == null)
                return;

            float now = Time.unscaledTime;
            if (_lastPlayedTime.TryGetValue(key, out float last) && (now - last) < MinRepeatCooldown)
                return;

            _lastPlayedTime[key] = now;

            float finalVol = Mathf.Clamp01(volumeScale * CypherSettings.MasterVolume * CypherSettings.SfxVolume);
            if (finalVol <= 0.001f)
                return;

            AudioSource channel = GetAvailableChannel();
            channel.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
            channel.PlayOneShot(clip, finalVol);
        }

        private AudioSource GetAvailableChannel()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].isPlaying)
                    return _pool[i];
            }
            return _pool[0];
        }

        public void PlaySwingKey(string sfxKey)
        {
            if (string.IsNullOrEmpty(sfxKey))
                sfxKey = "swish1";
            PlaySound(sfxKey, 0.78f, 0.06f);
        }

        public void PlayRoundGong() => PlaySound("gong", 0.95f, 0.02f);

        public void PlayMatchVictory() => PlaySound("win", 0.95f, 0.02f);

        public void PlayJump() => PlaySound("m_pl_jump1", 0.72f, 0.06f);

        public void PlayBodyfall() => PlaySound("bodyfall1", 0.85f, 0.04f);

        public void OnCombatHit(HitEvent ev, WeaponType attackerWeapon)
        {
            if (ev.WasBlocked)
            {
                PlaySound("armor", 0.88f);
                TriggerHaptic(false);
                return;
            }

            if (attackerWeapon == WeaponType.Katana)
            {
                PlaySound("sword_pierce", ev.CausedKnockdown ? 1.0f : 0.88f);
            }
            else if (attackerWeapon == WeaponType.Nunchaku)
            {
                PlaySound(ev.CausedKnockdown ? "super_hit1" : "hit2", 0.92f);
            }
            else
            {
                PlaySound(ev.CausedKnockdown ? "hit3" : (Random.value > 0.5f ? "hit1" : "hit2"), 0.88f);
            }

            if (ev.CausedKnockdown)
            {
                PlaySound("bodyfall1", 0.95f);
                PlaySound("m_pl_hit1", 0.85f);
                TriggerHaptic(true);
            }
        }

        private static void TriggerHaptic(bool heavy)
        {
            if (!CypherSettings.HapticsEnabled)
                return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (heavy)
                Handheld.Vibrate();
#endif
        }
    }
}
