using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Táticas dos bots por modo de jogo e por mapa (só no host). O <see cref="BotBrain"/> trata da pontaria, do
    /// desvio de obstáculos, da lava e da tempestade; aqui decide-se PARA ONDE ir e QUEM atacar em cada modo:
    /// <list type="bullet">
    /// <item>PIQUE-GEMAS: apanhar as gemas mais próximas, caçar quem leva muitas, e recuar para casa quando a
    ///   equipa está em contagem (ou com muitas gemas), continuando a disparar.</item>
    /// <item>GEMA PERDIDA: patrulhar a zona de busca do minimapa (os bots não podem apanhar a gema; servem de oposição).</item>
    /// <item>SHOWDOWN: preferir alvos com pouca vida; em Duos/Quads não se afastar da equipa; com o tempo, fechar
    ///   para o centro do mapa nos mapas sem tempestade (20 jogadores não ficam a vaguear).</item>
    /// <item>TEAM DEATHMATCH 5v5 (Wipeout, Pelourinho e Fogo): jogar em esquadra — recuar para junto da equipa com
    ///   pouca vida, reagrupar, focar o alvo do colega e avançar juntos para a frente de combate entre as bases
    ///   (no Fogo, à volta da cratera, fora da lava) quando não há inimigo à vista.</item>
    /// <item>Modos de equipa (Knockout, Pique-Gemas): reagrupar com a equipa e focar o mesmo alvo.</item>
    /// <item>Mapas: alcance de visão proporcional ao tamanho do mapa (NOS Zona é maior) e centro calculado
    ///   pelos waypoints de cada mapa.</item>
    /// </list>
    /// </summary>
    public static class BotTactics
    {
        public struct Goal
        {
            public Vector3 position;
            /// <summary>Distância a que o bot pára.</summary>
            public float stop;
            /// <summary>Ir para lá mesmo com um inimigo à vista (continua a disparar enquanto anda).</summary>
            public bool overrideCombat;
            public string reason;
        }

        static MapInfo s_CenterFor;
        static Vector3 s_Center;
        static readonly Dictionary<int, Vector3> s_Home = new Dictionary<int, Vector3>();
        static MapInfo s_HomeFor;

        /// <summary>Até onde um bot "vê" inimigos: 45 m nos mapas pequenos, mais nos grandes (NOS Zona).</summary>
        public static float SightRange => Mathf.Clamp(MapInfo.HalfSize * 1.15f, 45f, 90f);

        /// <summary>Centro de combate do mapa (média dos waypoints; origem se não houver).</summary>
        public static Vector3 MapCenter
        {
            get
            {
                var info = MapInfo.Instance;
                if (info == s_CenterFor) return s_Center;
                s_CenterFor = info;
                s_Center = Vector3.zero;
                if (info != null && info.waypoints != null && info.waypoints.Length > 0)
                {
                    foreach (var w in info.waypoints) s_Center += w;
                    s_Center /= info.waypoints.Length;
                }
                return s_Center;
            }
        }

        /// <summary>Lado de casa da equipa (média dos spawns da equipa), para recuar com gemas.</summary>
        public static bool TryTeamHome(int team, out Vector3 home)
        {
            home = default;
            if (team < 0) return false;
            if (s_HomeFor != MapInfo.Instance) { s_Home.Clear(); s_HomeFor = MapInfo.Instance; }
            if (s_Home.TryGetValue(team, out home)) return true;
            int n = 0; var sum = Vector3.zero;
            foreach (var sp in SpawnPoint.All)
                if (sp != null && sp.team == team && !sp.deathmatchOnly && !sp.showdownOnly) { sum += sp.transform.position; n++; }
            if (n == 0) return false;
            home = sum / n;
            s_Home[team] = home;
            return true;
        }

        /// <summary>Ajuste da pontuação de um alvo (menor = preferido), conforme o modo.</summary>
        public static float TargetBias(PlayerNetwork self, PlayerNetwork target)
        {
            var mm = MatchManager.Instance;
            if (mm == null || !mm.IsSpawned) return 0f;
            float bias = 0f;
            switch (mm.Mode.Value)
            {
                case GameMode.GemGrab:
                    // quem leva gemas é o alvo principal
                    if (GemGrabManager.IsActive) bias -= Mathf.Min(GemGrabManager.Instance.CarriedBy(target.Id), 10) * 3f;
                    break;
                case GameMode.Showdown:
                    // acabar com quem está fraco (uma vida por ronda)
                    bias += HealthFraction(target) * 10f;
                    break;
                case GameMode.LostGem:
                    // os humanos é que procuram a gema: são o alvo
                    if (target.IsBot) bias += 20f;
                    break;
            }
            // Modos de equipa: focar o alvo que um colega já está a atacar
            if (MatchManager.IsTeamMode(mm.Mode.Value) || mm.ShowdownTeamsActive)
                foreach (var mate in PlayerNetwork.All)
                    if (mate != null && mate != self && mate.IsBot && !mate.Health.IsDead && MatchManager.AreTeammates(self, mate) &&
                        mate.Bot != null && mate.Bot.CurrentTarget == target)
                    { bias -= 4f; break; }
            return bias;
        }

        static float HealthFraction(PlayerNetwork p) =>
            p.Health.MaxHealth > 0 ? Mathf.Clamp01(p.Health.Health.Value / (float)p.Health.MaxHealth) : 1f;

        /// <summary>Objetivo do modo para este bot (null = nenhum: combate/vaguear normal).</summary>
        public static bool TryGoal(PlayerNetwork self, bool enemyVisible, float enemyDistance, out Goal goal)
        {
            goal = default;
            var mm = MatchManager.Instance;
            if (mm == null || !mm.IsSpawned || self == null) return false;
            var pos = self.transform.position;

            switch (mm.Mode.Value)
            {
                case GameMode.GemGrab:
                    if (TryGemGrabGoal(self, pos, enemyVisible, enemyDistance, out goal)) return true;
                    break;
                case GameMode.LostGem:
                    if (TryLostGemGoal(mm, pos, out goal)) return true;
                    break;
                case GameMode.Showdown:
                    if (mm.ShowdownWaiting.Value) break;   // à espera de jogadores: vagueia
                    if (TryRegroup(self, pos, enemyVisible, 12f, out goal)) return true;
                    if (!enemyVisible && TryShowdownClose(mm, pos, out goal)) return true;
                    break;
                case GameMode.Wipeout:
                    if (TryTeamDeathmatchGoal(self, pos, enemyVisible, enemyDistance, out goal)) return true;
                    break;
                case GameMode.Knockout:
                    if (TryRegroup(self, pos, enemyVisible, 10f, out goal)) return true;
                    break;
            }
            return false;
        }

        // ------------------------------------------------------------------ Pique-Gemas

        static bool TryGemGrabGoal(PlayerNetwork self, Vector3 pos, bool enemyVisible, float enemyDistance, out Goal goal)
        {
            goal = default;
            var gm = GemGrabManager.Instance;
            if (!GemGrabManager.IsActive || gm.Gems == null) return false;
            int team = self.TeamId.Value;
            int carried = gm.CarriedBy(self.Id);

            // Equipa em contagem ou muitas gemas comigo: recuar para casa, a disparar, para não as perder
            bool countdownMine = gm.CountdownTeam.Value == team && team >= 0;
            if ((countdownMine && carried > 0) || carried >= 4)
            {
                if (TryTeamHome(team, out var home))
                {
                    goal = new Goal { position = home, stop = 4f, overrideCombat = true, reason = "recuar com gemas" };
                    return true;
                }
            }

            // Gema disponível mais próxima
            double now = gm.NetworkManager != null ? gm.NetworkManager.ServerTime.Time : 0;
            float best = float.MaxValue; Vector3 bestGem = default; bool found = false;
            for (int i = 0; i < gm.Gems.Count; i++)
            {
                var g = gm.Gems[i];
                float d = Vector3.Distance(pos, g.To);
                // a gema ainda em voo também serve de destino se já estiver a cair perto
                if (!g.IsAvailable(now) && d > 12f) continue;
                if (d < best) { best = d; bestGem = g.To; found = true; }
            }
            if (found)
            {
                // gema muito perto: vai buscá-la mesmo a combater; longe: só sem inimigo perto
                bool grab = best < 7f || !enemyVisible || enemyDistance > 14f;
                if (grab)
                {
                    goal = new Goal { position = bestGem, stop = 0.4f, overrideCombat = best < 7f, reason = "apanhar gema" };
                    return true;
                }
            }

            // Sem gemas no chão: controlar o meio (o gerador)
            if (!enemyVisible && gm.spawnPoint != null)
            {
                goal = new Goal { position = gm.spawnPoint.position, stop = 6f, reason = "controlar o gerador" };
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ TEAM DEATHMATCH 5v5

        static bool TryTeamDeathmatchGoal(PlayerNetwork self, Vector3 pos, bool enemyVisible, float enemyDistance, out Goal goal)
        {
            goal = default;
            // Pouca vida a meio de um combate: recuar para o colega mais próximo (a disparar) em vez de morrer sozinho
            if (enemyVisible && enemyDistance < 25f && HealthFraction(self) < 0.35f && TryNearestMate(self, pos, out var mate, out var mateDist) && mateDist > 4f)
            {
                goal = new Goal { position = mate.transform.position, stop = 3f, overrideCombat = true, reason = "recuar para a equipa" };
                return true;
            }
            // Longe da esquadra: reagrupar
            if (TryRegroup(self, pos, enemyVisible, 10f, out goal)) return true;
            // Sem inimigo à vista: a esquadra avança junta para a frente de combate (entre as duas bases)
            if (!enemyVisible)
            {
                var front = TeamDeathmatchFront;
                if (new Vector2(pos.x - front.x, pos.z - front.z).magnitude > 8f)
                {
                    goal = new Goal { position = front, stop = 6f, reason = "avançar com a equipa" };
                    return true;
                }
            }
            return false;
        }

        static MapInfo s_FrontFor;
        static Vector3 s_Front;

        /// <summary>
        /// Frente de combate do TEAM DEATHMATCH: o waypoint mais perto do meio das duas bases que não está na lava
        /// (no Pelourinho é a praça; no Fogo o meio é a cratera de lava, por isso fica na rocha à volta dela).
        /// </summary>
        public static Vector3 TeamDeathmatchFront
        {
            get
            {
                var info = MapInfo.Instance;
                if (info == s_FrontFor) return s_Front;
                s_FrontFor = info;
                var mid = TryTeamHome(0, out var blue) && TryTeamHome(1, out var red) ? (blue + red) * 0.5f : MapCenter;
                s_Front = mid;
                if (info != null && info.waypoints != null)
                {
                    float best = float.MaxValue;
                    foreach (var w in info.waypoints)
                    {
                        if (LavaArea.Instance != null && LavaArea.Instance.IsLava(w, out _)) continue;
                        float d = new Vector2(w.x - mid.x, w.z - mid.z).sqrMagnitude;
                        if (d < best) { best = d; s_Front = w; }
                    }
                }
                return s_Front;
            }
        }

        static bool TryNearestMate(PlayerNetwork self, Vector3 pos, out PlayerNetwork mate, out float dist)
        {
            mate = null; dist = float.MaxValue;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || p == self || !p.IsSpawned || p.Health.IsDead || !MatchManager.AreTeammates(self, p)) continue;
                float d = Vector3.Distance(pos, p.transform.position);
                if (d < dist) { dist = d; mate = p; }
            }
            return mate != null;
        }

        // ------------------------------------------------------------------ Gema Perdida

        static bool TryLostGemGoal(MatchManager mm, Vector3 pos, out Goal goal)
        {
            goal = default;
            if (mm.LostGemHintLevel.Value < 1) return false;
            var zone = mm.LostGemZone.Value;   // x, raio, z
            var center = new Vector3(zone.x, pos.y, zone.z);
            float radius = Mathf.Max(3f, zone.y);
            // dentro da zona: patrulha (vagueia por pontos da zona); fora: entra na zona
            if (Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(center.x, 0f, center.z)) > radius * 0.9f)
            {
                goal = new Goal { position = center, stop = radius * 0.5f, reason = "ir para a zona de busca" };
                return true;
            }
            return false;
        }

        /// <summary>Dentro da zona da Gema Perdida: o próximo ponto de patrulha cai dentro da zona.</summary>
        public static bool TryLostGemPatrolPoint(out Vector3 point)
        {
            point = default;
            var mm = MatchManager.Instance;
            if (mm == null || !mm.IsSpawned || mm.Mode.Value != GameMode.LostGem || mm.LostGemHintLevel.Value < 1) return false;
            var zone = mm.LostGemZone.Value;
            var r = Random.insideUnitCircle * Mathf.Max(3f, zone.y) * 0.8f;
            point = new Vector3(zone.x + r.x, 0f, zone.z + r.y);
            return true;
        }

        // ------------------------------------------------------------------ equipas e Showdown

        /// <summary>Longe da equipa e sem inimigo à vista: voltar para perto do colega vivo mais próximo.</summary>
        static bool TryRegroup(PlayerNetwork self, Vector3 pos, bool enemyVisible, float maxGap, out Goal goal)
        {
            goal = default;
            if (enemyVisible) return false;
            PlayerNetwork nearest = null; float best = float.MaxValue;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || p == self || !p.IsSpawned || p.Health.IsDead || !MatchManager.AreTeammates(self, p)) continue;
                float d = Vector3.Distance(pos, p.transform.position);
                if (d < best) { best = d; nearest = p; }
            }
            if (nearest == null || best <= maxGap) return false;
            goal = new Goal { position = nearest.transform.position, stop = maxGap * 0.5f, reason = "reagrupar" };
            return true;
        }

        /// <summary>
        /// Showdown sem tempestade (todos os mapas menos o Fogo): à medida que o tempo passa, os bots fecham para o
        /// centro do mapa para a ronda acabar (raio de 100% do mapa no início até 25% no fim).
        /// </summary>
        static bool TryShowdownClose(MatchManager mm, Vector3 pos, out Goal goal)
        {
            goal = default;
            if (StormManager.IsActive) return false;   // a tempestade já faz isto
            float total = Mathf.Max(60f, mm.matchMinutes * 60f);
            float progress = 1f - Mathf.Clamp01(mm.TimeRemaining / total);
            float radius = Mathf.Lerp(MapInfo.HalfSize, MapInfo.HalfSize * 0.25f, progress);
            var center = MapCenter;
            var flat = new Vector3(pos.x - center.x, 0f, pos.z - center.z);
            if (flat.magnitude <= radius) return false;
            goal = new Goal { position = center, stop = radius * 0.8f, reason = "fechar para o centro" };
            return true;
        }

        /// <summary>Ponto de patrulha conforme o modo (Gema Perdida: dentro da zona; Showdown: perto do centro).</summary>
        public static bool TryWanderPoint(out Vector3 point)
        {
            if (TryLostGemPatrolPoint(out point)) return true;
            var mm = MatchManager.Instance;
            if (mm != null && mm.IsSpawned && (mm.Mode.Value == GameMode.Showdown || mm.Mode.Value == GameMode.Deathmatch) &&
                MapInfo.Instance != null && MapInfo.Instance.waypoints != null && MapInfo.Instance.waypoints.Length > 0 && Random.value < 0.6f)
            {
                // waypoint mais perto do centro entre 3 sorteados: os bots encontram-se em vez de se espalharem
                var center = MapCenter;
                point = MapInfo.RandomWaypoint();
                for (int i = 0; i < 2; i++)
                {
                    var w = MapInfo.RandomWaypoint();
                    if ((w - center).sqrMagnitude < (point - center).sqrMagnitude) point = w;
                }
                return true;
            }
            point = default;
            return false;
        }
    }
}
