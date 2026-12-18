using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>Ponto de spawn. Escolhe-se o mais afastado dos inimigos vivos (com alguma variação).
    /// Em modos de equipa, se o mapa tiver spawns marcados com equipa, cada jogador só usa os da sua.
    /// Spawns "só Deathmatch" (ex.: interiores das casas da Cidade Velha): no Deathmatch o jogador reaparece num deles
    /// ao acaso (longe de quem está vivo); nos outros modos são ignorados.</summary>
    public class SpawnPoint : MonoBehaviour
    {
        [Tooltip("-1 = qualquer equipa; 0 = azul; 1 = vermelha.")]
        public int team = -1;
        [Tooltip("Só é usado no Deathmatch, onde o respawn passa a ser aleatório entre estes pontos.")]
        public bool deathmatchOnly = false;
        [Tooltip("Ponto extra do Showdown (até 20 jogadores, online e LAN): ignorado em todos os outros modos.")]
        public bool showdownOnly = false;

        static readonly List<SpawnPoint> s_All = new List<SpawnPoint>();
        static readonly List<KeyValuePair<float, SpawnPoint>> s_Scored = new List<KeyValuePair<float, SpawnPoint>>();

        /// <summary>Spawns ativos na cena.</summary>
        public static IReadOnlyList<SpawnPoint> All => s_All;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_All.Clear(); s_Reserved.Clear(); s_ReservedAt.Clear(); }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        public static void Pick(PlayerNetwork forPlayer, out Vector3 position, out float yaw)
        {
            if (s_All.Count == 0)
            {
                position = new Vector3(0f, 3f, 0f);
                yaw = 0f;
                return;
            }

            // Deathmatch com spawns próprios (interiores): ponto ao acaso, de preferência sem ninguém vivo por perto
            if (IsDeathmatch() && PickDeathmatch(forPlayer, out position, out yaw)) return;

            // Cooperativo: os dois jogadores reaparecem juntos (no ponto mais perto do parceiro vivo)
            if (MatchManager.IsCoopActive && MatchManager.IsCoopTeam(forPlayer))
            {
                PlayerNetwork mate = null;
                foreach (var p in PlayerNetwork.All)
                    if (p != forPlayer && MatchManager.IsCoopTeam(p) && !p.Health.IsDead) { mate = p; break; }
                if (mate != null)
                {
                    SpawnPoint nearest = null;
                    float best = float.MaxValue;
                    foreach (var sp in s_All)
                    {
                        if (sp.deathmatchOnly || sp.showdownOnly) continue;
                        float d = Vector3.Distance(sp.transform.position, mate.transform.position);
                        if (d < best) { best = d; nearest = sp; }
                    }
                    position = ClearCoopPosition(nearest.transform.position, forPlayer);
                    yaw = nearest.transform.eulerAngles.y;
                    return;
                }
            }
            // Showdown Online em Duos/Quads: a equipa nasce junta (o primeiro escolhe o ponto, os outros ficam ao lado)
            var sdMatch = MatchManager.Instance;
            if (sdMatch != null && sdMatch.IsSpawned && sdMatch.ShowdownTeamsActive && sdMatch.ServerTryTeamAnchor(forPlayer, out var anchor))
            {
                position = ClearCoopPosition(anchor, forPlayer);
                yaw = 0f;
                float bestD = float.MaxValue;
                foreach (var sp in s_All)
                {
                    float d = (sp.transform.position - anchor).sqrMagnitude;
                    if (d < bestD) { bestD = d; yaw = sp.transform.eulerAngles.y; }
                }
                return;
            }

            // Spawns da equipa do jogador (se o mapa os tiver e o modo for por equipas)
            int myTeam = -1;
            if (forPlayer != null && MatchManager.Instance != null && MatchManager.Instance.IsSpawned &&
                MatchManager.IsTeamMode(MatchManager.Instance.Mode.Value))
                myTeam = forPlayer.TeamId.Value;
            bool teamSpawns = false;
            if (myTeam >= 0)
                foreach (var sp in s_All)
                    if (!sp.deathmatchOnly && sp.team == myTeam) { teamSpawns = true; break; }

            // Showdown (até 20 jogadores, online e LAN): usa todos os pontos do mapa e conta os pontos acabados de reservar,
            // porque no início da ronda todos nascem no mesmo instante (as posições no servidor ainda são as antigas).
            bool sdAll = sdMatch != null && sdMatch.IsSpawned && sdMatch.Mode.Value == GameMode.Showdown &&
                ShowdownRules.Capacity(MatchManager.CurrentMapKey) > 0;   // Showdown online e LAN (até 20)
            s_Scored.Clear();
            foreach (var sp in s_All)
            {
                if ((sp.deathmatchOnly || sp.showdownOnly) && !sdAll) continue;
                if (teamSpawns && sp.team != myTeam) continue;
                float minDist = 999f;
                if (sdAll)
                    foreach (var entry in s_Reserved)
                        if (forPlayer != null && entry.Key != forPlayer.Id && Time.unscaledTime - s_ReservedAt[entry.Key] < 2f)
                            minDist = Mathf.Min(minDist, Vector3.Distance(entry.Value, sp.transform.position));
                foreach (var p in PlayerNetwork.All)
                {
                    if (p == null || p == forPlayer || !p.IsSpawned || p.Health.IsDead) continue;
                    // Cooperativo: os inimigos nascem longe dos jogadores (ignoram-se uns aos outros)
                    if (MatchManager.IsCoopActive && !MatchManager.IsCoopTeam(forPlayer) && !MatchManager.IsCoopTeam(p)) continue;
                    minDist = Mathf.Min(minDist, Vector3.Distance(p.transform.position, sp.transform.position));
                }
                s_Scored.Add(new KeyValuePair<float, SpawnPoint>(minDist, sp));
            }

            if (s_Scored.Count == 0)
            {
                position = new Vector3(0f, 3f, 0f);
                yaw = 0f;
                return;
            }
            s_Scored.Sort((a, b) => b.Key.CompareTo(a.Key));
            int pickFrom = Mathf.Min(sdAll ? 1 : 3, s_Scored.Count);
            var chosen = s_Scored[Random.Range(0, pickFrom)].Value;

            // Ponto ocupado (ex.: 10 jogadores a nascer juntos no início): procura um lugar livre à volta.
            bool coopMate = MatchManager.IsCoopActive && MatchManager.IsCoopTeam(forPlayer);
            if (coopMate || !ClearForPlayer(chosen.transform.position, forPlayer))
                position = ClearCoopPosition(chosen.transform.position, forPlayer);
            else
            {
                position = chosen.transform.position;
                if (forPlayer != null) { s_Reserved[forPlayer.Id] = position; s_ReservedAt[forPlayer.Id] = Time.unscaledTime; }
            }
            yaw = chosen.transform.eulerAngles.y;
            if (sdAll && forPlayer != null) { s_Reserved[forPlayer.Id] = position; s_ReservedAt[forPlayer.Id] = Time.unscaledTime; }
            if (sdMatch != null && sdMatch.IsSpawned && sdMatch.ShowdownTeamsActive) sdMatch.ServerSetTeamAnchor(forPlayer, position);
        }

        static readonly List<SpawnPoint> s_Candidates = new List<SpawnPoint>();

        static bool IsDeathmatch() =>
            MatchManager.Instance != null && MatchManager.Instance.IsSpawned && !MatchManager.IsCoopActive &&
            MatchManager.Instance.Mode.Value == GameMode.Deathmatch;

        /// <summary>Respawn aleatório entre os spawns "só Deathmatch": primeiro os livres e sem ninguém vivo a menos de
        /// SafeRadius; se não houver, qualquer livre; por fim qualquer um. Devolve false se o mapa não os tiver.</summary>
        static bool PickDeathmatch(PlayerNetwork forPlayer, out Vector3 position, out float yaw)
        {
            const float SafeRadius = 8f;
            position = default;
            yaw = 0f;
            SpawnPoint chosen = null;
            for (int pass = 0; pass < 3 && chosen == null; pass++)
            {
                s_Candidates.Clear();
                foreach (var sp in s_All)
                {
                    if (!sp.deathmatchOnly) continue;
                    var p = sp.transform.position;
                    if (pass < 2 && !ClearForPlayer(p, forPlayer)) continue;
                    if (pass == 0)
                    {
                        bool near = false;
                        foreach (var pl in PlayerNetwork.All)
                        {
                            if (pl == null || pl == forPlayer || !pl.IsSpawned || pl.Health.IsDead) continue;
                            if ((pl.transform.position - p).sqrMagnitude < SafeRadius * SafeRadius) { near = true; break; }
                        }
                        if (near) continue;
                    }
                    s_Candidates.Add(sp);
                }
                if (s_Candidates.Count > 0) chosen = s_Candidates[Random.Range(0, s_Candidates.Count)];
            }
            if (chosen == null) return false;
            position = chosen.transform.position;
            yaw = chosen.transform.eulerAngles.y;
            if (forPlayer != null) { s_Reserved[forPlayer.Id] = position; s_ReservedAt[forPlayer.Id] = Time.unscaledTime; }
            return true;
        }

        static readonly Dictionary<ulong, Vector3> s_Reserved = new Dictionary<ulong, Vector3>();
        static readonly Dictionary<ulong, float> s_ReservedAt = new Dictionary<ulong, float>();

        static bool ClearForPlayer(Vector3 point, PlayerNetwork self)
        {
            foreach (var player in PlayerNetwork.All)
            {
                if (player == null || player == self || !player.IsSpawned || player.Health.IsDead) continue;
                Vector3 d = point - player.transform.position; d.y = 0;
                if (d.sqrMagnitude < 2.2f * 2.2f) return false;
            }
            foreach (var entry in s_Reserved)
                if (self != null && entry.Key != self.Id && Time.unscaledTime - s_ReservedAt[entry.Key] < 2f &&
                    (entry.Value - point).sqrMagnitude < 2.2f * 2.2f) return false;
            foreach (var col in Physics.OverlapCapsule(point + Vector3.up * 0.55f, point + Vector3.up * 1.45f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (col.GetComponentInParent<PlayerNetwork>() != self) return false;
            return true;
        }

        static Vector3 ClearCoopPosition(Vector3 origin, PlayerNetwork self)
        {
            for (int ring = 0; ring <= 3; ring++)
                for (int i = 0; i < (ring == 0 ? 1 : 12); i++)
                {
                    float angle = i * Mathf.PI / 6f;
                    Vector3 candidate = origin + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (ring * 2.5f);
                    if (!Physics.Raycast(candidate + Vector3.up * 2f, Vector3.down, out var ground, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (ground.normal.y < 0.7f || ground.collider.GetComponentInParent<PlayerNetwork>() != null) continue;
                    candidate = ground.point + Vector3.up * 0.04f;
                    if (!ClearForPlayer(candidate, self)) continue;
                    if (self != null) { s_Reserved[self.Id] = candidate; s_ReservedAt[self.Id] = Time.unscaledTime; }
                    return candidate;
                }
            foreach (var sp in s_All)
                if (!sp.deathmatchOnly && !sp.showdownOnly && ClearForPlayer(sp.transform.position, self)) return sp.transform.position;
            // No clear location: defer to the original map spawn, never stack vertically.
            return origin;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = deathmatchOnly ? new Color(1f, 0.85f, 0.2f, 0.9f) : team == 0 ? new Color(0.25f, 0.5f, 1f, 0.9f) : team == 1 ? new Color(1f, 0.3f, 0.25f, 0.9f) : new Color(0.2f, 1f, 0.4f, 0.8f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.9f, new Vector3(0.8f, 1.8f, 0.8f));
            Gizmos.DrawLine(transform.position + Vector3.up, transform.position + Vector3.up + transform.forward * 1.5f);
        }
    }
}
