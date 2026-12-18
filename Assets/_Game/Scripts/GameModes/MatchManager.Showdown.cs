using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Showdown Online (Solo / Duos / Quads), sempre decidido no anfitrião:
    /// <list type="bullet">
    /// <item>Uma vida por jogador, sem respawn; vence o último jogador ou a última equipa com alguém vivo; ninguém vivo = empate.</item>
    /// <item>A ronda só começa com pelo menos 2 jogadores (Solo) ou 2 equipas completas e nenhuma incompleta (Duos/Quads).
    ///   Até lá os jogadores esperam vivos, sem combate e sem tempestade.</item>
    /// <item>Quem entra a meio de uma ronda fica de fora (eliminado/espectador) até à ronda seguinte.</item>
    /// <item>Uma desconexão durante a ronda conta como eliminação.</item>
    /// </list>
    /// Vale online e no PLAY LOCAL nos mapas da tabela (<see cref="ShowdownRules"/>); na Pradaria (LAN) fica o Showdown clássico.
    /// </summary>
    public partial class MatchManager
    {
        const string KeyShowdownVariant = "fpslan.sdvariant";

        /// <summary>Variante escolhida no menu pelo anfitrião (só conta no Showdown Online).</summary>
        public static ShowdownVariant MenuShowdownVariant
        {
            get => (ShowdownVariant)Mathf.Clamp(Prefs.GetInt(KeyShowdownVariant, 0), 0, 2);
            set => Prefs.SetInt(KeyShowdownVariant, (int)value);
        }

        public readonly NetworkVariable<bool> ShowdownOnline = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<ShowdownVariant> ShowdownVariantVar = new NetworkVariable<ShowdownVariant>(ShowdownVariant.Solo);
        /// <summary>À espera de jogadores/equipas completas para começar a ronda (sem combate).</summary>
        public readonly NetworkVariable<bool> ShowdownWaiting = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<FixedString128Bytes> ShowdownWaitReason = new NetworkVariable<FixedString128Bytes>();
        /// <summary>Participantes da ronda atual (ids de PlayerNetwork). Quem não está aqui espera pela próxima ronda.</summary>
        public NetworkList<ulong> ShowdownRoster;

        readonly Dictionary<int, Vector3> m_ShowdownTeamAnchors = new Dictionary<int, Vector3>();
        float m_NextShowdownWaitCheck;

        static FixedString64Bytes Fs64(string text)
        {
            var f = new FixedString64Bytes();
            f.CopyFromTruncated(text ?? "");
            return f;
        }

        static FixedString128Bytes Fs128(string text)
        {
            var f = new FixedString128Bytes();
            f.CopyFromTruncated(text ?? "");
            return f;
        }

        void InitShowdownLists()
        {
            if (ShowdownRoster == null) ShowdownRoster = new NetworkList<ulong>();
        }

        public bool IsShowdownOnline => IsSpawned && Mode.Value == GameMode.Showdown && ShowdownOnline.Value;
        /// <summary>Showdown Online em Duos/Quads: há colegas de equipa (sem dano entre eles).</summary>
        public bool ShowdownTeamsActive => IsShowdownOnline && ShowdownRules.TeamSize(ShowdownVariantVar.Value) > 1;
        public bool ShowdownRoundActive => IsShowdownOnline && Phase.Value == MatchPhase.Playing && !ShowdownWaiting.Value;

        public bool InShowdownRoster(ulong playerId)
        {
            if (ShowdownRoster == null) return false;
            foreach (var id in ShowdownRoster) if (id == playerId) return true;
            return false;
        }

        /// <summary>Jogador que entrou a meio da ronda e espera pela seguinte.</summary>
        public bool IsWaitingForNextRound(PlayerNetwork p) => p != null && ShowdownRoundActive && !InShowdownRoster(p.Id);

        public static string CurrentMapKey => ShowdownRules.MapKeyForScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

        /// <summary>
        /// Servidor (ServerStartMatch): prepara o Showdown Online. Devolve false fora do online (o LAN segue o fluxo antigo).
        /// </summary>
        bool ServerShowdownSetup()
        {
            // Online e PLAY LOCAL: Solo/Duos/Quads nos mapas da tabela. Na LAN, os mapas sem variantes (Pradaria)
            // ficam com o Showdown clássico de antes.
            bool online = ConnectionManager.Instance != null && ConnectionManager.Instance.IsOnline;
            bool variants = online || ShowdownRules.HasShowdownOnline(CurrentMapKey);
            ShowdownOnline.Value = variants;
            if (!variants)
            {
                ShowdownVariantVar.Value = ShowdownVariant.Solo;
                ShowdownWaiting.Value = false;
                ShowdownRoster.Clear();
                return false;
            }

            var variant = MenuShowdownVariant;
            string map = CurrentMapKey;
            string invalid = ShowdownRules.ValidateCombination(map, variant);
            if (invalid.Length > 0)
            {
                // O anfitrião já recusa estas combinações ao criar a sala; isto é a última defesa no servidor.
                Debug.LogWarning("[Showdown] Combinação inválida (" + map + " / " + variant + "): " + invalid + " A usar SOLO.");
                variant = ShowdownVariant.Solo;
            }
            ShowdownVariantVar.Value = variant;
            ServerShowdownTryBeginRound(true);
            return true;
        }

        /// <summary>Começa a ronda se houver jogadores/equipas suficientes; senão fica (ou continua) à espera.</summary>
        void ServerShowdownTryBeginRound(bool firstCheck)
        {
            var players = ShowdownParticipantsInOrder();
            string reason = ShowdownRules.CanStartRound(ShowdownVariantVar.Value, players.Count);
            if (reason.Length > 0)
            {
                bool wasWaiting = ShowdownWaiting.Value;
                ShowdownWaiting.Value = true;
                ShowdownWaitReason.Value = Fs128(reason);
                ShowdownRoster.Clear();
                PhaseEndTime.Value = NetworkManager.ServerTime.Time + 3600.0;
                if (!wasWaiting || firstCheck)
                {
                    foreach (var p in players) { p.TeamId.Value = -1; if (p.Health.IsDead || firstCheck) p.Health.ServerRespawn(); }
                    if (StormManager.Instance != null) StormManager.Instance.ServerRestart();   // parada enquanto se espera
                }
                return;
            }

            // ---- nova ronda: equipas, vidas e tempo do zero
            ShowdownWaiting.Value = false;
            ShowdownWaitReason.Value = default;
            ShowdownRoster.Clear();
            m_EliminationOrder.Clear();
            m_ShowdownTeamAnchors.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                players[i].TeamId.Value = ShowdownRules.TeamForIndex(ShowdownVariantVar.Value, i);
                ShowdownRoster.Add(players[i].Id);
            }
            foreach (var p in players)
            {
                p.Kills.Value = 0;
                p.Deaths.Value = 0;
                p.Assists.Value = 0;
                p.Combat.ServerResetSuper();
                p.Health.ServerRespawn();
            }
            DestructibleCover.ServerRestoreAll();
            if (StormManager.Instance != null) StormManager.Instance.ServerRestart();
            if (LavaJets.Instance != null) LavaJets.Instance.ServerRestart();
            MatchStatsTracker.ServerBeginMatch(NetworkManager.ServerTime.Time);
            PhaseEndTime.Value = NetworkManager.ServerTime.Time + matchMinutes * 60f;
        }

        /// <summary>Participantes por ordem estável: humanos pela ordem de entrada, depois os bots.</summary>
        static List<PlayerNetwork> ShowdownParticipantsInOrder()
        {
            var list = new List<PlayerNetwork>();
            foreach (var p in PlayerNetwork.All)
                if (p != null && p.IsSpawned) list.Add(p);
            list.Sort((a, b) => a.IsBot != b.IsBot ? (a.IsBot ? 1 : -1) : a.Id.CompareTo(b.Id));
            return list;
        }

        /// <summary>Servidor, a cada frame do Showdown Online.</summary>
        void ServerShowdownUpdate()
        {
            if (Phase.Value != MatchPhase.Playing) return;

            if (ShowdownWaiting.Value)
            {
                if (Time.unscaledTime < m_NextShowdownWaitCheck) return;
                m_NextShowdownWaitCheck = Time.unscaledTime + 0.5f;
                ServerShowdownTryBeginRound(false);
                return;
            }

            // Desconexão = eliminação: participantes da ronda que já não existem entram na ordem de eliminação.
            foreach (var id in ShowdownRoster)
                if (PlayerNetwork.Find(id) == null && !m_EliminationOrder.Contains(id)) m_EliminationOrder.Add(id);

            int result = ShowdownRules.ResolveByAliveTeams(AliveRosterTeams());
            if (result != -2) ServerShowdownEnd(result);
        }

        IEnumerable<int> AliveRosterTeams()
        {
            foreach (var p in PlayerNetwork.All)
                if (p != null && p.IsSpawned && !p.Health.IsDead && InShowdownRoster(p.Id))
                    yield return p.TeamId.Value;
        }

        /// <summary>Fim do tempo: mais membros vivos; depois mais vida somada; igual = empate.</summary>
        void ServerShowdownTimeout()
        {
            if (ShowdownWaiting.Value) { PhaseEndTime.Value = NetworkManager.ServerTime.Time + 3600.0; return; }
            var alive = new Dictionary<int, int>();
            var health = new Dictionary<int, int>();
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || !p.IsSpawned || p.Health.IsDead || !InShowdownRoster(p.Id)) continue;
                int t = p.TeamId.Value;
                alive[t] = (alive.TryGetValue(t, out var a) ? a : 0) + 1;
                health[t] = (health.TryGetValue(t, out var h) ? h : 0) + Mathf.Max(0, p.Health.Health.Value);
            }
            int best = -1; bool tie = false;
            foreach (var t in alive.Keys)
            {
                if (best < 0) { best = t; continue; }
                int c = alive[t].CompareTo(alive[best]);
                if (c == 0) c = health[t].CompareTo(health[best]);
                if (c > 0) { best = t; tie = false; }
                else if (c == 0) tie = true;
            }
            ServerShowdownEnd(tie ? -1 : best);
        }

        /// <summary>Termina a ronda: equipa vencedora (Solo: a equipa é o próprio jogador) ou -1 = empate.</summary>
        void ServerShowdownEnd(int winningTeam)
        {
            if (Phase.Value != MatchPhase.Playing) return;
            if (winningTeam < 0) { ServerEndDraw(); return; }

            var names = new List<string>();
            foreach (var p in ShowdownParticipantsInOrder())
                if (p.TeamId.Value == winningTeam && InShowdownRoster(p.Id)) names.Add(p.DisplayName);
            string title;
            if (ShowdownRules.TeamSize(ShowdownVariantVar.Value) == 1) title = names.Count > 0 ? names[0] : "Nobody";
            else title = "TEAM " + (winningTeam + 1) + " · " + string.Join(" & ", names);

            Phase.Value = MatchPhase.Ended;
            IsRoundIntermission.Value = false;
            WinnerName.Value = Fs64(title);
            PhaseEndTime.Value = NetworkManager.ServerTime.Time + resultsSeconds;
            int team = winningTeam;
            ServerSendRewards(p => p.TeamId.Value == team && InShowdownRoster(p.Id), false);
        }

        /// <summary>Servidor (PlayerHealth): um jogador acabado de entrar a meio da ronda não nasce vivo.</summary>
        public bool ServerHoldsLateJoiner(PlayerNetwork p) => IsServer && IsWaitingForNextRound(p);

        /// <summary>Servidor (SpawnPoint): Duos/Quads nascem juntos. Devolve true e o ponto da equipa se já houver um.</summary>
        public bool ServerTryTeamAnchor(PlayerNetwork p, out Vector3 anchor)
        {
            anchor = default;
            if (!IsServer || !ShowdownTeamsActive || p == null || p.TeamId.Value < 0) return false;
            return m_ShowdownTeamAnchors.TryGetValue(p.TeamId.Value, out anchor);
        }

        public void ServerSetTeamAnchor(PlayerNetwork p, Vector3 position)
        {
            if (!IsServer || !ShowdownTeamsActive || p == null || p.TeamId.Value < 0) return;
            m_ShowdownTeamAnchors[p.TeamId.Value] = position;
        }

        /// <summary>Texto do HUD do Showdown Online (cliente e anfitrião).</summary>
        public string ShowdownHudDetail()
        {
            if (ShowdownWaiting.Value) return ShowdownWaitReason.Value.ToString();
            int alivePlayers = 0;
            var teams = new HashSet<int>();
            foreach (var p in PlayerNetwork.All)
                if (p != null && p.IsSpawned && !p.Health.IsDead && InShowdownRoster(p.Id)) { alivePlayers++; teams.Add(p.TeamId.Value); }
            return ShowdownRules.TeamSize(ShowdownVariantVar.Value) == 1
                ? "ALIVE " + alivePlayers
                : "ALIVE " + alivePlayers + " · TEAMS " + teams.Count;
        }
    }
}
