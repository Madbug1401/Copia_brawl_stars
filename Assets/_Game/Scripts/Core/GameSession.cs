using UnityEngine;

namespace FPSLAN
{
    /// <summary>Preferências locais do jogador (nome, personagem, sensibilidade, último IP).</summary>
    public static class GameSession
    {
        const string KeyName = "fpslan.name";
        const string KeyHero = "fpslan.hero";
        const string KeySens = "fpslan.sens";
        const string KeyIp = "fpslan.ip";
        const string KeyAimSensitivity = "fpslan.aim.sensitivity";
        const string KeyScopeFov = "fpslan.aim.scopeFov";
        const string KeyPadEnabled = "fpslan.pad.enabled";
        const string KeyPadLook = "fpslan.pad.look";
        const string KeyPadInvertY = "fpslan.pad.invertY";
        const string KeyPadMove = "fpslan.pad.move";
        const string KeyPadDeadL = "fpslan.pad.deadL";
        const string KeyPadDeadR = "fpslan.pad.deadR";
        const string KeyMasterVolume = "fpslan.audio.masterVolume";
        const string KeyMuted = "fpslan.audio.muted";

        public static string LocalName
        {
            get => Prefs.GetString(KeyName, "Player" + Random.Range(10, 99));
            set => Prefs.SetString(KeyName, Sanitize(value));
        }

        public static int LocalHeroId
        {
            get => Prefs.GetInt(KeyHero, 0);
            set => Prefs.SetInt(KeyHero, value);
        }

        public static float Sensitivity
        {
            get => GetClampedFloat(KeySens, 2f, 0.2f, 10f);
            set => Prefs.SetFloat(KeySens, Mathf.Clamp(value, 0.2f, 10f));
        }

        public static float AimSensitivity
        {
            get => GetClampedFloat(KeyAimSensitivity, 0.5f, 0.2f, 1f);
            set => Prefs.SetFloat(KeyAimSensitivity, Mathf.Clamp(value, 0.2f, 1f));
        }

        /// <summary>Limites do zoom da luneta (campo de visão em graus): menos graus = mais zoom.</summary>
        public const float ScopeMinFov = 10f, ScopeMaxFov = 55f, ScopeDefaultFov = 32f;
        /// <summary>Campo de visão normal da 1.ª pessoa (para mostrar o zoom como "4.0x").</summary>
        public const float NormalFov = 85f;
        /// <summary>A mirar com as outras armas (sem luneta): zoom ligeiro (campo de visão em graus).</summary>
        public const float AimDownSightsFov = 64f;

        public static float ScopeFieldOfView
        {
            get => GetClampedFloat(KeyScopeFov, ScopeDefaultFov, ScopeMinFov, ScopeMaxFov);
            set => Prefs.SetFloat(KeyScopeFov, Mathf.Clamp(value, ScopeMinFov, ScopeMaxFov));
        }

        /// <summary>Roda do rato na luneta: cada passo para a frente aproxima ~18%, para trás afasta. Fica guardado.</summary>
        public static void ZoomScope(float notches)
        {
            if (Mathf.Approximately(notches, 0f)) return;
            ScopeFieldOfView = ScopeFieldOfView * Mathf.Pow(0.82f, notches);
        }

        /// <summary>Ampliação da luneta em relação à vista normal (ex.: 3.5x).</summary>
        public static float ScopeMagnification =>
            Mathf.Tan(NormalFov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(ScopeFieldOfView * 0.5f * Mathf.Deg2Rad);

        /// <summary>Comando PlayStation ativo (definições ▸ controlos).</summary>
        public static bool ControllerEnabled
        {
            get => Prefs.GetInt(KeyPadEnabled, 1) == 1;
            set => Prefs.SetInt(KeyPadEnabled, value ? 1 : 0);
        }

        /// <summary>Sensibilidade do stick direito (1 = 200°/s no máximo).</summary>
        public static float ControllerLookSensitivity
        {
            get => GetClampedFloat(KeyPadLook, 1f, 0.3f, 3f);
            set => Prefs.SetFloat(KeyPadLook, Mathf.Clamp(value, 0.3f, 3f));
        }

        /// <summary>Sensibilidade do stick esquerdo (andar): &gt;1 chega à velocidade máxima com menos inclinação.</summary>
        public static float ControllerMoveSensitivity
        {
            get => GetClampedFloat(KeyPadMove, 1f, 0.5f, 2f);
            set => Prefs.SetFloat(KeyPadMove, Mathf.Clamp(value, 0.5f, 2f));
        }

        /// <summary>Zona morta dos sticks (fração do curso ignorada perto do centro).</summary>
        public static float ControllerDeadZoneL
        {
            get => GetClampedFloat(KeyPadDeadL, 0.18f, 0.02f, 0.5f);
            set => Prefs.SetFloat(KeyPadDeadL, Mathf.Clamp(value, 0.02f, 0.5f));
        }

        public static float ControllerDeadZoneR
        {
            get => GetClampedFloat(KeyPadDeadR, 0.18f, 0.02f, 0.5f);
            set => Prefs.SetFloat(KeyPadDeadR, Mathf.Clamp(value, 0.02f, 0.5f));
        }

        public static bool ControllerInvertY
        {
            get => Prefs.GetInt(KeyPadInvertY, 0) == 1;
            set => Prefs.SetInt(KeyPadInvertY, value ? 1 : 0);
        }

        public static float MasterVolume
        {
            get => GetClampedFloat(KeyMasterVolume, 1f, 0f, 1f);
            set
            {
                float volume = Mathf.Clamp01(value);
                Prefs.SetFloat(KeyMasterVolume, volume);
                if (volume > 0.001f) Prefs.SetInt(KeyMuted, 0);   // mexer no volume tira o mudo
                ApplyAudioSettings();
            }
        }

        const string KeyVoiceEnabled = "fpslan.voice.enabled", KeyVoiceVolume = "fpslan.voice.volume";
        const string KeyVoiceMode = "fpslan.voice.mode", KeyVoiceSensitivity = "fpslan.voice.sensitivity";

        /// <summary>Modo da voz: carregar para falar, automático (deteta a voz) ou desligado.</summary>
        public static VoiceMode VoiceMode
        {
            get
            {
                // versão anterior só tinha ligado/desligado
                int fallback = Prefs.GetInt(KeyVoiceEnabled, 1) == 0 ? (int)VoiceMode.Off : (int)VoiceMode.PushToTalk;
                int v = Prefs.GetInt(KeyVoiceMode, fallback);
                return v >= 0 && v <= 2 ? (VoiceMode)v : VoiceMode.PushToTalk;
            }
            set { Prefs.SetInt(KeyVoiceMode, (int)value); Prefs.Save(); }
        }

        /// <summary>Voz por proximidade ligada (micro + ouvir os outros).</summary>
        public static bool VoiceEnabled => VoiceMode != VoiceMode.Off;

        /// <summary>Modo automático: 0 = só voz alta, 1 = apanha tudo.</summary>
        public static float VoiceSensitivity
        {
            get => GetClampedFloat(KeyVoiceSensitivity, 0.6f, 0f, 1f);
            set => Prefs.SetFloat(KeyVoiceSensitivity, Mathf.Clamp01(value));
        }

        /// <summary>Nível (RMS) a partir do qual o modo automático começa a transmitir.</summary>
        public static float VoiceActivationThreshold => Mathf.Lerp(0.06f, 0.004f, VoiceSensitivity);

        /// <summary>Volume das vozes dos outros jogadores (0..1).</summary>
        public static float VoiceVolume
        {
            get => GetClampedFloat(KeyVoiceVolume, 1f, 0f, 1f);
            set => Prefs.SetFloat(KeyVoiceVolume, Mathf.Clamp01(value));
        }

        const string KeyAimToggle = "fpslan.aimToggle";

        /// <summary>Mira da Lince (botão direito): falso = manter premido; verdadeiro = carregar para entrar na luneta e outra vez para sair.</summary>
        public static bool AimToggle
        {
            get => Prefs.GetInt(KeyAimToggle, 0) == 1;
            set { Prefs.SetInt(KeyAimToggle, value ? 1 : 0); Prefs.Save(); InputReader.ResetAimToggle(); }
        }

        const string KeyLeanToggle = "fpslan.leanToggle";

        /// <summary>Inclinar (Q/E): falso = manter a tecla premida; verdadeiro = carregar uma vez para inclinar e outra para voltar.</summary>
        public static bool LeanToggle
        {
            get => Prefs.GetInt(KeyLeanToggle, 0) == 1;
            set { Prefs.SetInt(KeyLeanToggle, value ? 1 : 0); Prefs.Save(); }
        }

        /// <summary>Silenciar sem perder o volume escolhido (botão de mudo do menu).</summary>
        public static bool Muted
        {
            get => Prefs.GetInt(KeyMuted, 0) == 1;
            set
            {
                Prefs.SetInt(KeyMuted, value ? 1 : 0);
                ApplyAudioSettings();
            }
        }

        public static void ApplyAudioSettings() => AudioListener.volume = Muted ? 0f : MasterVolume;

        static float GetClampedFloat(string key, float fallback, float minimum, float maximum)
        {
            float value = Prefs.GetFloat(key, fallback);
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                Debug.LogWarning("Preferência numérica inválida '" + key + "'; será usada a predefinição.");
                value = fallback;
                Prefs.SetFloat(key, fallback);
            }
            return Mathf.Clamp(value, minimum, maximum);
        }

        public static string LastIp
        {
            get => Prefs.GetString(KeyIp, "127.0.0.1");
            set => Prefs.SetString(KeyIp, value);
        }

        /// <summary>Nomes curtos e só com caracteres de 1–2 bytes, para caberem num FixedString64Bytes.</summary>
        public static string Sanitize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Player";
            var sb = new System.Text.StringBuilder();
            foreach (var c in s.Trim())
            {
                if (c < 32 || c >= 0x800) continue;
                sb.Append(c);
                if (sb.Length >= 16) break;
            }
            return sb.Length == 0 ? "Player" : sb.ToString();
        }
    }
}
