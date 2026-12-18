using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>Quanta ajuda o jogo dá para encontrar a gema.</summary>
    public enum LostGemDifficulty : byte { Easy, Normal, Hard }

    /// <summary>
    /// Modo "Gema Perdida" (LOST GEM): o host esconde uma gema num dos esconderijos do mapa (GEM_Land_* do gerador,
    /// ou os waypoints se o mapa não tiver gerador). Ganha o primeiro jogador humano a chegar a ela.
    /// Pistas por tempo (4 níveis): zona de busca no minimapa que encolhe, direção, medidor quente/frio e, no fim,
    /// um feixe de luz sobre a gema. Tudo decidido no host; os clientes só leem as NetworkVariables.
    /// Opções do menu (host): dificuldade das pistas, duração e combate ligado/desligado.
    /// HUD, minimapa e a gema visível: <see cref="LostGemHud"/>.
    /// </summary>
    public partial class MatchManager
    {
        // ------------------------------------------------------------------ opções do menu (guardadas no host)

        const string KeyLostGemDifficulty = "fpslan.lostgem.diff";
        const string KeyLostGemMinutes = "fpslan.lostgem.minutes";
        const string KeyLostGemCombat = "fpslan.lostgem.combat";
        static readonly int[] s_LostGemMinuteOptions = { 2, 3, 4, 5, 8 };

        public static LostGemDifficulty MenuLostGemDifficulty
        {
            get => (LostGemDifficulty)Mathf.Clamp(Prefs.GetInt(KeyLostGemDifficulty, (int)LostGemDifficulty.Normal), 0, 2);
            set => Prefs.SetInt(KeyLostGemDifficulty, (int)value);
        }

        /// <summary>Duração da partida em minutos (sem vencedor quando o tempo acaba).</summary>
        public static int MenuLostGemMinutes
        {
            get => Mathf.Clamp(Prefs.GetInt(KeyLostGemMinutes, 4), 2, 8);
            set => Prefs.SetInt(KeyLostGemMinutes, Mathf.Clamp(value, 2, 8));
        }

        /// <summary>false (por defeito) = modo pacífico: ninguém dispara nem leva dano, só se procura.</summary>
        public static bool MenuLostGemCombat
        {
            get => Prefs.GetInt(KeyLostGemCombat, 0) == 1;
            set => Prefs.SetInt(KeyLostGemCombat, value ? 1 : 0);
        }

        public static void CycleMenuLostGemMinutes()
        {
            int current = MenuLostGemMinutes, index = 0;
            for (int i = 0; i < s_LostGemMinuteOptions.Length; i++) if (s_LostGemMinuteOptions[i] == current) index = i;
            MenuLostGemMinutes = s_LostGemMinuteOptions[(index + 1) % s_LostGemMinuteOptions.Length];
        }

        // ------------------------------------------------------------------ estado replicado

        public const int LostGemMaxHintLevel = 4;
        public const float LostGemPickupRadius = 1.9f;

        /// <summary>Posição da gema (a gema flutua um pouco acima deste ponto).</summary>
        public readonly NetworkVariable<Vector3> LostGemPosition = new NetworkVariable<Vector3>();
        /// <summary>Zona de busca: x/z = centro, y = raio em metros. A gema está sempre lá dentro, nunca ao centro.</summary>
        public readonly NetworkVariable<Vector3> LostGemZone = new NetworkVariable<Vector3>();
        /// <summary>Pistas já dadas (1 a 4). No nível 4 a gema é assinalada por um feixe de luz.</summary>
        public readonly NetworkVariable<byte> LostGemHintLevel = new NetworkVariable<byte>(0);
        public readonly NetworkVariable<byte> LostGemDifficultyValue = new NetworkVariable<byte>((byte)LostGemDifficulty.Normal);
        public readonly NetworkVariable<bool> LostGemCombat = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<double> LostGemStartTime = new NetworkVariable<double>(0);
        public readonly NetworkVariable<float> LostGemDuration = new NetworkVariable<float>(240f);
        /// <summary>Sobe 1 em cada partida: os clientes recriam a gema e limpam o HUD.</summary>
        public readonly NetworkVariable<int> LostGemRound = new NetworkVariable<int>(0);

        // raio da zona de busca por nível de pista (metros) e momento em que cada pista aparece (fração da duração)
        static readonly float[][] s_LostGemZoneRadius =
        {
            new[] { 100f, 55f, 28f, 12f },   // fácil
            new[] { 130f, 75f, 38f, 16f },   // normal
            new[] { 160f, 100f, 55f, 24f },  // difícil
        };
        static readonly float[][] s_LostGemHintAt =
        {
            new[] { 0f, 0.20f, 0.40f, 0.60f },
            new[] { 0f, 0.25f, 0.50f, 0.75f },
            new[] { 0f, 0.30f, 0.60f, 0.88f },
        };
        // nível de pista a partir do qual o medidor quente/frio aparece
        static readonly int[] s_LostGemMeterFrom = { 1, 2, 3 };

        int m_LostGemLastSpot = -1;

        public bool IsLostGem => IsSpawned && Mode.Value == GameMode.LostGem;
        /// <summary>Gema Perdida sem combate: IsCombatActive fica falso (ninguém dispara nem leva dano).</summary>
        public bool LostGemPeaceful => Mode.Value == GameMode.LostGem && !LostGemCombat.Value;
        int LostGemDifficultyIndex => Mathf.Clamp(LostGemDifficultyValue.Value, 0, 2);
        public LostGemDifficulty LostGemDifficultyNow => (LostGemDifficulty)LostGemDifficultyIndex;
        public bool LostGemMeterEnabled => LostGemHintLevel.Value >= s_LostGemMeterFrom[LostGemDifficultyIndex];
        public bool LostGemBeaconActive => LostGemHintLevel.Value >= LostGemMaxHintLevel;

        /// <summary>0→1 ao longo da partida.</summary>
        public float LostGemProgress
        {
            get
            {
                if (!IsSpawned || NetworkManager == null || LostGemDuration.Value <= 0.01f) return 0f;
                return Mathf.Clamp01((float)(NetworkManager.ServerTime.Time - LostGemStartTime.Value) / LostGemDuration.Value);
            }
        }

        /// <summary>Segundos até à próxima pista (-1 se já foram todas dadas).</summary>
        public float LostGemSecondsToNextHint
        {
            get
            {
                int level = LostGemHintLevel.Value;
                if (level >= LostGemMaxHintLevel || level < 1) return -1f;
                float at = s_LostGemHintAt[LostGemDifficultyIndex][level];
                return Mathf.Max(0f, (at - LostGemProgress) * LostGemDuration.Value);
            }
        }

        // ------------------------------------------------------------------ servidor

        void ServerLostGemStart(float seconds)
        {
            LostGemDifficultyValue.Value = (byte)MenuLostGemDifficulty;
            LostGemCombat.Value = MenuLostGemCombat;
            LostGemDuration.Value = seconds;
            LostGemStartTime.Value = NetworkManager.ServerTime.Time;
            LostGemPosition.Value = ServerLostGemPickSpot();
            LostGemHintLevel.Value = 0;
            LostGemRound.Value++;
            ServerLostGemSetHint(1);
        }

        /// <summary>Esconderijo ao acaso (nunca o mesmo duas partidas seguidas).</summary>
        Vector3 ServerLostGemPickSpot()
        {
            var gems = GemGrabManager.Instance;
            if (gems != null && gems.landingPoints != null && gems.landingPoints.Length > 0)
            {
                int n = gems.landingPoints.Length, pick = Random.Range(0, n);
                for (int tries = 0; tries < 8 && (pick == m_LostGemLastSpot || gems.landingPoints[pick] == null); tries++)
                    pick = Random.Range(0, n);
                if (gems.landingPoints[pick] != null)
                {
                    m_LostGemLastSpot = pick;
                    return gems.landingPoints[pick].position;
                }
            }

            var map = MapInfo.Instance;
            if (map != null && map.waypoints != null && map.waypoints.Length > 0)
            {
                int n = map.waypoints.Length, pick = Random.Range(0, n);
                if (n > 1 && pick == m_LostGemLastSpot) pick = (pick + 1) % n;
                m_LostGemLastSpot = pick;
                return map.waypoints[pick] + Vector3.up * 0.6f;
            }

            var r = Random.insideUnitCircle * MapInfo.HalfSize * 0.7f;
            return new Vector3(r.x, 0.6f, r.y);
        }

        /// <summary>Nova pista: a zona de busca encolhe (fica dentro da anterior e nunca centrada na gema).</summary>
        void ServerLostGemSetHint(int level)
        {
            level = Mathf.Clamp(level, 1, LostGemMaxHintLevel);
            float radius = s_LostGemZoneRadius[LostGemDifficultyIndex][level - 1];
            var gem = LostGemPosition.Value;
            var previous = LostGemZone.Value;
            var center = new Vector2(gem.x, gem.z);
            for (int tries = 0; tries < 16; tries++)
            {
                var candidate = new Vector2(gem.x, gem.z) + Random.insideUnitCircle * radius * 0.65f;
                center = candidate;
                if (level == 1) break;
                // a nova zona tem de caber dentro da anterior
                if (Vector2.Distance(candidate, new Vector2(previous.x, previous.z)) + radius <= previous.y + 0.5f) break;
            }
            LostGemZone.Value = new Vector3(center.x, radius, center.y);
            LostGemHintLevel.Value = (byte)level;
        }

        /// <summary>Servidor, em cada frame da partida. Devolve true se a partida terminou (gema encontrada).</summary>
        bool ServerLostGemUpdate()
        {
            int level = LostGemHintLevel.Value;
            if (level >= 1 && level < LostGemMaxHintLevel && LostGemProgress >= s_LostGemHintAt[LostGemDifficultyIndex][level])
                ServerLostGemSetHint(level + 1);

            var gem = LostGemPosition.Value;
            float best = LostGemPickupRadius * LostGemPickupRadius;
            PlayerNetwork finder = null;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || !p.IsSpawned || p.IsBot || p.Health.IsDead) continue;
                var d = p.transform.position - gem;
                d.y *= 0.5f;   // a gema flutua: a altura conta menos
                float sq = d.sqrMagnitude;
                if (sq <= best) { best = sq; finder = p; }
            }
            if (finder == null) return false;

            MatchStatsTracker.ServerOnObjective(finder);
            LostGemFoundRpc(new FixedString64Bytes(finder.DisplayName));
            ServerEndMatch(finder);
            return true;
        }

        void ServerLostGemTimeout()
        {
            LostGemFoundRpc(default);
            ServerEndDraw();
        }

        [Rpc(SendTo.Everyone)]
        void LostGemFoundRpc(FixedString64Bytes finder)
        {
            string name = finder.ToString();
            if (string.IsNullOrEmpty(name)) GameUI.Toast("TIME IS UP · NOBODY FOUND THE GEM", new Color(1f, 0.56f, 0.4f));
            else GameUI.Toast(name.ToUpperInvariant() + " FOUND THE LOST GEM!", new Color(0.82f, 0.6f, 1f));
            LostGemHud.NotifyFound(name);
        }
    }
}
