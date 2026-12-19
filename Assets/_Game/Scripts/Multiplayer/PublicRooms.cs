using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Salas públicas online: uma lista de salas abertas, ao lado das salas privadas (código) e da LAN.
    ///
    /// Não há rede nova: uma sala pública é uma sala online normal do <see cref="ConnectionManager"/> (Unity Relay,
    /// mesmo host, mesmo fluxo de jogo); a única diferença é que o host a anuncia no serviço Lobby do Unity
    /// (pacote com.unity.services.multiplayer, já usado pelo Relay) como um "cartaz" com o código Relay, o nome,
    /// os jogadores, o estado, o mapa e o modo. O Lobby serve só de diretório: ninguém entra no lobby do serviço,
    /// e a partida continua a começar pelo fluxo de sempre (menu → modo/mapa/personagem → sala).
    ///
    /// Privacidade (garantida aqui, não só no ecrã):
    /// • só <see cref="BeginHosting"/> publica; o host de uma sala privada nunca chama o serviço Lobby, por isso uma
    ///   sala privada não tem cartaz e não pode aparecer na lista;
    /// • os cartazes são criados com IsPrivate = false e marcados com <see cref="KeyPublic"/> = "1" (campo indexado
    ///   S1); a pesquisa pede só esses (filtro no servidor) e cada resultado é verificado outra vez;
    /// • entrar pelo fluxo público aceita só um id de cartaz da lista (<see cref="ValidateForJoin"/>), nunca um
    ///   código escrito à mão: o código Relay vem do próprio cartaz público, revalidado na hora do clique.
    /// Quando a sala fecha (o host sai, a ligação cai ou o jogo fecha) o cartaz é apagado; se o host desaparecer
    /// sem conseguir apagar, o serviço deixa de o mostrar quando faltam os "heartbeats" e a lista ignora cartazes
    /// parados há mais de <see cref="StaleSeconds"/>.
    /// </summary>
    public class PublicRooms : MonoBehaviour
    {
        // ------------------------------------------------------------------ dados do cartaz (Lobby)
        public const string KeyPublic = "pub";     // "1" — indexado (S1), filtro da pesquisa
        public const string KeyCode = "code";      // código Relay da sala (só existe em cartazes públicos)
        public const string KeyState = "st";       // "open" | "playing" | "ended"
        public const string KeyPlayers = "np";     // humanos ligados
        public const string KeyMax = "mp";         // máximo de humanos
        public const string KeyJoinable = "ok";    // "1" se a partida aceita entrar a meio
        public const string KeyMap = "map";
        public const string KeyMode = "mode";
        public const string KeyVersion = "ver";    // só builds iguais se conseguem ligar (o Netcode recusa as outras)

        public const float HeartbeatSeconds = 15f;
        public const float StaleSeconds = 75f;
        const float UpdateCheckSeconds = 2f;

        public static PublicRooms Instance { get; private set; }

        /// <summary>Uma linha da lista de jogos públicos.</summary>
        public class RoomInfo
        {
            public string LobbyId, Name, Code, State, Map, Mode, Version;
            public int Players, MaxPlayers;
            public bool AcceptsLateJoin;
            public bool IsFull => Players >= MaxPlayers;
            public bool InMatch => State == "playing" || State == "ended";
            /// <summary>Pode-se carregar em «Entrar»: não está cheia, aceita entrar (ou ainda não começou) e é a mesma versão.</summary>
            public bool CanJoin => !IsFull && (!InMatch || AcceptsLateJoin) && Version == Application.version;
            public string StateLabel =>
                IsFull ? "Cheia" :
                State == "open" ? "À espera" :
                State == "ended" ? "Fim de partida" : "Em jogo";
        }

        // ------------------------------------------------------------------ estado da lista (clientes)
        public static readonly List<RoomInfo> Rooms = new List<RoomInfo>();
        public static bool Refreshing { get; private set; }
        public static string ListError { get; private set; } = "";
        public static float LastRefreshTime { get; private set; } = -1f;

        // ------------------------------------------------------------------ estado do anúncio (host)
        string m_LobbyId;                // cartaz desta sala (vazio = esta sala não está anunciada)
        string m_PublishedSignature = "";
        float m_NextHeartbeat, m_NextCheck;
        bool m_Busy, m_Closing;

        /// <summary>A sala que este PC aloja está anunciada como pública.</summary>
        public static bool IsHostingPublic => Instance != null && !string.IsNullOrEmpty(Instance.m_LobbyId);

        static PublicRooms Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("PublicRooms");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PublicRooms>();
            return Instance;
        }

        // ================================================================== host: anunciar

        /// <summary>
        /// Chamado pelo <see cref="ConnectionManager"/> depois de a sala online (Relay) ficar a correr, apenas quando
        /// o host escolheu «Criar sala pública». Cria o cartaz público com o código Relay.
        /// </summary>
        public static void BeginHosting(string relayCode)
        {
            if (string.IsNullOrEmpty(relayCode)) return;
            Ensure().PublishAsync(relayCode);
        }

        /// <summary>Retira o anúncio (sala fechada). Seguro de chamar quando não há anúncio.</summary>
        public static void EndHosting()
        {
            if (Instance != null) Instance.CloseAsync();
        }

        async void PublishAsync(string code)
        {
            if (m_Busy) return;
            m_Busy = true;
            m_Closing = false;
            try
            {
                await ConnectionManager.EnsureServicesSignedInAsync();
                var snap = Snapshot();
                var options = new CreateLobbyOptions
                {
                    IsPrivate = false,
                    Data = new Dictionary<string, DataObject>
                    {
                        { KeyPublic, new DataObject(DataObject.VisibilityOptions.Public, "1", DataObject.IndexOptions.S1) },
                        { KeyCode, new DataObject(DataObject.VisibilityOptions.Public, code) },
                        { KeyVersion, new DataObject(DataObject.VisibilityOptions.Public, Application.version) },
                    },
                };
                Fill(options.Data, snap);
                // O lobby do serviço é só o cartaz: o único membro é o host (os jogadores entram pelo Relay).
                var lobby = await LobbyService.Instance.CreateLobbyAsync(RoomName(), Mathf.Max(2, ConnectionManager.MaxPlayers), options);
                if (!HostStillRunning() || m_Closing)
                {
                    await SafeDelete(lobby.Id);
                    return;
                }
                m_LobbyId = lobby.Id;
                m_PublishedSignature = snap.Signature;
                m_NextHeartbeat = Time.unscaledTime + HeartbeatSeconds;
                m_NextCheck = Time.unscaledTime + UpdateCheckSeconds;
                Debug.Log("[PublicRooms] Public room listed: " + lobby.Id + " (" + lobby.Name + ")");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[PublicRooms] Could not list the public room: " + e);
                if (ConnectionManager.Instance != null) ConnectionManager.Instance.SetNotice("The room is running, but it could not be listed in public games. Share the code instead.");
            }
            finally { m_Busy = false; }
        }

        async void CloseAsync()
        {
            m_Closing = true;
            var id = m_LobbyId;
            m_LobbyId = null;
            m_PublishedSignature = "";
            if (!string.IsNullOrEmpty(id)) await SafeDelete(id);
        }

        static async Task SafeDelete(string id)
        {
            try { await LobbyService.Instance.DeleteLobbyAsync(id); Debug.Log("[PublicRooms] Public room removed: " + id); }
            catch (System.Exception e) { Debug.LogWarning("[PublicRooms] Could not remove " + id + " (expires on its own): " + e.Message); }
        }

        static bool HostStillRunning()
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening && nm.IsServer && ConnectionManager.Instance != null && ConnectionManager.Instance.IsOnline;
        }

        void Update()
        {
            if (string.IsNullOrEmpty(m_LobbyId)) return;
            // A sala fechou (o host saiu, mudou de cena ou perdeu a ligação): tira-a da lista.
            if (!HostStillRunning()) { CloseAsync(); return; }
            if (m_Busy) return;
            float now = Time.unscaledTime;
            if (now >= m_NextHeartbeat) { m_NextHeartbeat = now + HeartbeatSeconds; HeartbeatAsync(m_LobbyId); }
            if (now >= m_NextCheck)
            {
                m_NextCheck = now + UpdateCheckSeconds;
                var snap = Snapshot();
                if (snap.Signature != m_PublishedSignature) UpdateAsync(m_LobbyId, snap);
            }
        }

        async void HeartbeatAsync(string id)
        {
            try { await LobbyService.Instance.SendHeartbeatPingAsync(id); }
            catch (System.Exception e) { Debug.LogWarning("[PublicRooms] Heartbeat failed: " + e.Message); }
        }

        async void UpdateAsync(string id, RoomSnapshot snap)
        {
            m_Busy = true;
            try
            {
                var data = new Dictionary<string, DataObject>();
                Fill(data, snap);
                await LobbyService.Instance.UpdateLobbyAsync(id, new UpdateLobbyOptions { Data = data });
                if (id == m_LobbyId) m_PublishedSignature = snap.Signature;
            }
            catch (System.Exception e) { Debug.LogWarning("[PublicRooms] Update failed (retrying): " + e.Message); }
            finally { m_Busy = false; }
        }

        void OnApplicationQuit()
        {
            // Melhor esforço: o pedido sai antes de o processo terminar na maior parte dos casos; senão o cartaz
            // deixa de aparecer sozinho (sem heartbeat / StaleSeconds).
            if (!string.IsNullOrEmpty(m_LobbyId))
            {
                try { LobbyService.Instance.DeleteLobbyAsync(m_LobbyId); } catch { }
                m_LobbyId = null;
            }
        }

        struct RoomSnapshot
        {
            public int players, max;
            public string state, map, mode;
            public bool lateJoin;
            public string Signature => players + "/" + max + "|" + state + "|" + map + "|" + mode + "|" + lateJoin;
        }

        static RoomSnapshot Snapshot()
        {
            var nm = NetworkManager.Singleton;
            var s = new RoomSnapshot
            {
                players = nm != null && nm.IsServer ? nm.ConnectedClientsIds.Count : 1,
                max = ConnectionManager.HumanLimit(),
                map = MapLabel(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name),
                mode = ModeLabel(),
                // O jogo aceita entradas a meio da partida (ConnectionManager.ApproveConnection só recusa sala cheia).
                lateJoin = true,
            };
            var mm = MatchManager.Instance;
            if (mm == null || !mm.IsSpawned) s.state = "open";
            else s.state = mm.Phase.Value == MatchPhase.Ended ? "ended" : "playing";
            return s;
        }

        static void Fill(Dictionary<string, DataObject> data, RoomSnapshot s)
        {
            data[KeyState] = new DataObject(DataObject.VisibilityOptions.Public, s.state);
            data[KeyPlayers] = new DataObject(DataObject.VisibilityOptions.Public, s.players.ToString());
            data[KeyMax] = new DataObject(DataObject.VisibilityOptions.Public, s.max.ToString());
            data[KeyJoinable] = new DataObject(DataObject.VisibilityOptions.Public, s.lateJoin ? "1" : "0");
            data[KeyMap] = new DataObject(DataObject.VisibilityOptions.Public, s.map);
            data[KeyMode] = new DataObject(DataObject.VisibilityOptions.Public, s.mode);
        }

        static string RoomName()
        {
            var n = (GameSession.LocalName ?? "").Trim();
            if (n.Length == 0) n = "Player";
            if (n.Length > 20) n = n.Substring(0, 20);
            return "Sala de " + n;
        }

        public static string MapLabel(string scene)
        {
            switch (scene)
            {
                case "CidadeVelha": return "Pelourinho (Cidade Velha)";
                case "NosZona": return "NOS Zona";
                case "Buracona": return "Buracona (Sal)";
                case "Fogo": return "Fogo";
                case "Arena": return "Pradaria";
                default: return scene;
            }
        }

        static string ModeLabel()
        {
            var mm = MatchManager.Instance;
            var mode = mm != null && mm.IsSpawned ? mm.Mode.Value : MatchManager.MenuSelectedMode;
            switch (mode)
            {
                case GameMode.ItTakesTwo: return "It Takes Two";
                case GameMode.GemGrab: return "Gem Rush";
                case GameMode.Showdown:
                {
                    var v = mm != null && mm.IsSpawned ? mm.ShowdownVariantVar.Value : MatchManager.MenuShowdownVariant;
                    return "Battle Royale " + (v == ShowdownVariant.Quads ? "Quads" : v == ShowdownVariant.Duos ? "Duos" : "Solo");
                }
                case GameMode.LostGem: return "Lost Gem";
                case GameMode.Knockout: return "Knockout";
                case GameMode.Wipeout: return "Team Deathmatch";
                default: return "Deathmatch";
            }
        }

        // ================================================================== clientes: lista e entrada

        /// <summary>Pede ao serviço a lista de salas públicas ativas (só cartazes públicos; filtro no servidor).</summary>
        public static void Refresh() => Ensure().RefreshAsync();

        async void RefreshAsync()
        {
            if (Refreshing) return;
            Refreshing = true;
            ListError = "";
            try
            {
                var list = await QueryAsync();
                Rooms.Clear();
                Rooms.AddRange(list);
            }
            catch (System.Exception e)
            {
                ListError = FriendlyError(e);
                Debug.LogWarning("[PublicRooms] Refresh failed: " + e);
            }
            finally
            {
                Refreshing = false;
                LastRefreshTime = Time.unscaledTime;
            }
        }

        static async Task<List<RoomInfo>> QueryAsync()
        {
            await ConnectionManager.EnsureServicesSignedInAsync();
            var options = new QueryLobbiesOptions
            {
                Count = 50,
                Filters = new List<QueryFilter>
                {
                    // Só cartazes marcados como públicos (o serviço nunca devolve lobbies privados na pesquisa).
                    new QueryFilter(QueryFilter.FieldOptions.S1, "1", QueryFilter.OpOptions.EQ),
                },
                Order = new List<QueryOrder> { new QueryOrder(false, QueryOrder.FieldOptions.Created) },
            };
            QueryResponse response = null;
            for (int attempt = 0; ; attempt++)
            {
                try { response = await LobbyService.Instance.QueryLobbiesAsync(options); break; }
                catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.RateLimited && attempt < 3)
                {
                    // O serviço aceita ~1 pesquisa por segundo: «Atualizar» seguido de «Entrar» não deve falhar por isso.
                    await Task.Delay(1100 * (attempt + 1));
                }
            }
            var result = new List<RoomInfo>();
            if (response?.Results == null) return result;
            string mine = Instance != null ? Instance.m_LobbyId : null;
            foreach (var lobby in response.Results)
            {
                var info = ToInfo(lobby);
                if (info == null || lobby.Id == mine) continue;
                result.Add(info);
            }
            return result;
        }

        /// <summary>
        /// Converte um cartaz numa linha da lista, ou null se não for uma sala pública válida e ativa
        /// (privado, sem marca pública, sem código, ou parado há demasiado tempo).
        /// </summary>
        static RoomInfo ToInfo(Lobby lobby)
        {
            if (lobby == null || lobby.IsPrivate || lobby.Data == null) return null;
            if (Get(lobby, KeyPublic) != "1") return null;
            var code = ConnectionManager.NormalizeRoomCode(Get(lobby, KeyCode));
            if (!ConnectionManager.IsValidRoomCode(code)) return null;
            var updated = lobby.LastUpdated.Kind == System.DateTimeKind.Local ? lobby.LastUpdated.ToUniversalTime() : lobby.LastUpdated;
            if (lobby.LastUpdated != default && (System.DateTime.UtcNow - updated).TotalSeconds > StaleSeconds + 60)
                return null;   // o host já não atualiza (fechou sem avisar)
            int.TryParse(Get(lobby, KeyPlayers), out var players);
            int.TryParse(Get(lobby, KeyMax), out var max);
            if (max <= 0) max = ConnectionManager.MaxPlayers;
            return new RoomInfo
            {
                LobbyId = lobby.Id,
                Name = string.IsNullOrEmpty(lobby.Name) ? "Public room" : lobby.Name,
                Code = code,
                State = Get(lobby, KeyState),
                Map = Get(lobby, KeyMap),
                Mode = Get(lobby, KeyMode),
                Version = Get(lobby, KeyVersion),
                Players = Mathf.Max(1, players),
                MaxPlayers = max,
                AcceptsLateJoin = Get(lobby, KeyJoinable) == "1",
            };
        }

        static string Get(Lobby lobby, string key) =>
            lobby.Data != null && lobby.Data.TryGetValue(key, out var d) && d != null ? d.Value ?? "" : "";

        /// <summary>Resultado de <see cref="ValidateForJoin"/>.</summary>
        public class JoinCheck
        {
            public bool Ok;
            public string Message = "";
            public RoomInfo Room;
        }

        /// <summary>
        /// Volta a perguntar ao serviço pela sala escolhida na lista, na hora do clique: se entretanto fechou,
        /// encheu ou a partida deixou de aceitar entradas, não entra. Só aceita ids de cartazes públicos.
        /// </summary>
        public static async Task<JoinCheck> ValidateForJoin(string lobbyId)
        {
            var check = new JoinCheck();
            if (string.IsNullOrEmpty(lobbyId)) { check.Message = "Escolhe uma sala da lista."; return check; }
            List<RoomInfo> fresh;
            try { fresh = await QueryAsync(); }
            catch (System.Exception e) { check.Message = FriendlyError(e); return check; }
            Rooms.Clear();
            Rooms.AddRange(fresh);
            LastRefreshTime = Time.unscaledTime;
            var room = fresh.Find(r => r.LobbyId == lobbyId);
            if (room == null) { check.Message = "Esta sala já fechou. A lista foi atualizada."; return check; }
            check.Room = room;
            if (room.Version != Application.version) { check.Message = "Esta sala usa outra versão do jogo."; return check; }
            if (room.IsFull) { check.Message = "A sala encheu entretanto. Escolhe outra."; return check; }
            if (room.InMatch && !room.AcceptsLateJoin) { check.Message = "A partida já começou nesta sala."; return check; }
            check.Ok = true;
            return check;
        }

        static string FriendlyError(System.Exception e)
        {
            var m = (e.Message ?? "").ToLowerInvariant();
            if (m.Contains("network") || m.Contains("connect") || m.Contains("timeout") || m.Contains("resolve") || m.Contains("unreachable"))
                return "Sem ligação à Internet (ou serviços Unity indisponíveis). Tenta de novo.";
            if (m.Contains("rate") || m.Contains("429") || m.Contains("too many"))
                return "Demasiados pedidos. Espera uns segundos e atualiza.";
            return "Não foi possível obter as salas públicas: " + e.Message;
        }
    }
}
