using System.Collections.Generic;

namespace FPSLAN
{
    /// <summary>Variante do Showdown Online: Solo (todos contra todos), Duos (equipas de 2) ou Quads (equipas de 4).</summary>
    public enum ShowdownVariant : byte
    {
        Solo = 0,
        Duos = 1,
        Quads = 2,
    }

    /// <summary>
    /// Regras do Showdown Online que dependem do mapa: variantes permitidas e lotação total (incluindo o anfitrião).
    /// Usado pelo menu, pelo anfitrião ao criar a sala, pela aprovação de ligações e pela lista pública,
    /// para que todos apliquem exatamente a mesma tabela.
    /// <list type="bullet">
    /// <item>NOS Zona: Solo, Duos e Quads · 20 jogadores.</item>
    /// <item>Pelourinho (Cidade Velha), Buracona e Fogo: Solo e Duos · 10 jogadores.</item>
    /// <item>Outros mapas (Pradaria, ...): sem Showdown Online.</item>
    /// </list>
    /// A mesma tabela vale no PLAY LOCAL (LAN); aí a Pradaria mantém o Showdown clássico (Solo, limite normal).
    /// </summary>
    public static class ShowdownRules
    {
        public const int BigMapCapacity = 20;
        public const int SmallMapCapacity = 10;

        static readonly ShowdownVariant[] s_All = { ShowdownVariant.Solo, ShowdownVariant.Duos, ShowdownVariant.Quads };
        static readonly ShowdownVariant[] s_SoloDuos = { ShowdownVariant.Solo, ShowdownVariant.Duos };
        static readonly ShowdownVariant[] s_None = new ShowdownVariant[0];

        /// <summary>Chave do mapa (menu) a partir do nome da cena; vazio se a cena não for um mapa conhecido.</summary>
        public static string MapKeyForScene(string scene)
        {
            switch (scene)
            {
                case "Arena": return "pradaria";
                case "CidadeVelha": return "santiago";
                case "Buracona": return "sal";
                case "Fogo": return "fogo";
                case "NosZona": return "noszona";
                default: return "";
            }
        }

        /// <summary>Variantes do Showdown Online permitidas no mapa (vazio = o mapa não tem Showdown Online).</summary>
        public static IReadOnlyList<ShowdownVariant> AllowedVariants(string mapKey)
        {
            switch (mapKey)
            {
                case "noszona": return s_All;
                case "santiago":
                case "sal":
                case "fogo": return s_SoloDuos;
                default: return s_None;
            }
        }

        public static bool HasShowdownOnline(string mapKey) => AllowedVariants(mapKey).Count > 0;

        public static bool IsAllowed(string mapKey, ShowdownVariant variant)
        {
            foreach (var v in AllowedVariants(mapKey)) if (v == variant) return true;
            return false;
        }

        /// <summary>Lotação total do Showdown Online no mapa (humanos, incluindo o anfitrião); 0 = sem Showdown Online.</summary>
        public static int Capacity(string mapKey)
        {
            switch (mapKey)
            {
                case "noszona": return BigMapCapacity;
                case "santiago":
                case "sal":
                case "fogo": return SmallMapCapacity;
                default: return 0;
            }
        }

        public static int TeamSize(ShowdownVariant variant) =>
            variant == ShowdownVariant.Quads ? 4 : variant == ShowdownVariant.Duos ? 2 : 1;

        public static string Label(ShowdownVariant variant) =>
            variant == ShowdownVariant.Quads ? "QUADS" : variant == ShowdownVariant.Duos ? "DUOS" : "SOLO";

        /// <summary>Nome do mapa para mensagens (o Pelourinho é o mapa da Cidade Velha).</summary>
        public static string MapName(string mapKey)
        {
            switch (mapKey)
            {
                case "noszona": return "NOS Zona";
                case "santiago": return "Pelourinho";
                case "sal": return "Buracona";
                case "fogo": return "Fogo";
                case "pradaria": return "Pradaria";
                default: return mapKey;
            }
        }

        /// <summary>
        /// Valida a combinação mapa + variante (anfitrião/servidor). Devolve "" se for válida, senão a mensagem a mostrar.
        /// </summary>
        public static string ValidateCombination(string mapKey, ShowdownVariant variant)
        {
            if (!HasShowdownOnline(mapKey))
                return "SHOWDOWN online is played in NOS Zona, Pelourinho, Buracona and Fogo. Choose one of these maps.";
            if (!IsAllowed(mapKey, variant))
                return MapName(mapKey) + " only has SOLO and DUOS. Choose SOLO or DUOS.";
            return "";
        }

        /// <summary>
        /// Uma ronda pode começar? Solo: pelo menos 2 jogadores. Duos/Quads: pelo menos 2 equipas e todas completas.
        /// <paramref name="players"/> conta todos os participantes (humanos e bots). Devolve "" se puder, senão o motivo.
        /// </summary>
        public static string CanStartRound(ShowdownVariant variant, int players)
        {
            int size = TeamSize(variant);
            if (size == 1)
                return players >= 2 ? "" : "WAITING FOR PLAYERS · " + players + "/2";
            int teams = players / size;
            if (players % size != 0)
                return "INCOMPLETE TEAM · " + players + " PLAYERS (TEAMS OF " + size + ")";
            if (teams < 2)
                return "WAITING FOR PLAYERS · " + players + "/" + (2 * size);
            return "";
        }

        /// <summary>Equipa de cada participante pela ordem dada (0, 0, 1, 1, ... em Duos). Solo: cada um na sua equipa.</summary>
        public static int TeamForIndex(ShowdownVariant variant, int index) => index / TeamSize(variant);

        /// <summary>
        /// Resultado de uma ronda a partir das equipas com pelo menos um membro vivo:
        /// 1 equipa viva → essa equipa ganha; 0 → empate; mais de uma → continua (-2).
        /// </summary>
        public static int ResolveByAliveTeams(IEnumerable<int> aliveTeamIds)
        {
            int winner = -1, count = 0;
            var seen = new HashSet<int>();
            foreach (var t in aliveTeamIds)
                if (seen.Add(t)) { winner = t; count++; }
            if (count == 0) return -1;      // ninguém vivo: empate
            if (count == 1) return winner;  // último jogador / equipa
            return -2;                      // a ronda continua
        }
    }
}
