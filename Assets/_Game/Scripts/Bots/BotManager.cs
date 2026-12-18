using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>Adiciona/remove bots (só no host). Os bots usam o mesmo prefab Player que os humanos.</summary>
    public static class BotManager
    {
        public const int MaxTotalPlayers = 10;   // Deathmatch em equipa até 5 contra 5

        public static BotDifficulty Difficulty = BotDifficulty.Normal;

        /// <summary>
        /// Máximo de participantes (humanos + bots). Showdown Online: a lotação do mapa (10 ou 20) também é o total;
        /// os outros modos e o LAN mantêm <see cref="MaxTotalPlayers"/>.
        /// </summary>
        public static int MaxTotal
        {
            get
            {
                int showdown = ConnectionManager.ShowdownOnlineCapacity();
                return showdown > 0 ? showdown : MaxTotalPlayers;
            }
        }

        static int s_Counter;

        public static int BotCount
        {
            get
            {
                int n = 0;
                foreach (var p in PlayerNetwork.All)
                    if (p != null && p.IsSpawned && p.IsBot) n++;
                return n;
            }
        }

        public static bool CanAdd
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return nm != null && nm.IsServer && PlayerNetwork.All.Count < MaxTotal;
            }
        }

        /// <summary>Host: adiciona um bot. heroId &lt; 0 = personagem aleatório.</summary>
        public static bool AddBot(int heroId = -1) => SpawnBot(heroId, Difficulty) != null;

        /// <summary>Host: cria um bot com dificuldade própria (usado pelas ondas do cooperativo). Devolve null se não houver lugar.</summary>
        public static PlayerNetwork SpawnBot(int heroId, BotDifficulty difficulty, string namePrefix = "Bot")
        {
            var nm = NetworkManager.Singleton;
            if (!CanAdd) return null;

            var prefab = nm.NetworkConfig.PlayerPrefab;
            if (prefab == null) return null;

            int hero = heroId >= 0 ? BrawlerRegistry.Sanitize(heroId) : BrawlerRegistry.RandomAvailableIndex();
            s_Counter++;
            string heroName = BrawlerRegistry.Get(hero).ShortName;
            // os nomes têm no máximo 16 letras: "Lupus Marinus" fica "Bot Lupus 3"
            if ((namePrefix + " " + heroName + " " + s_Counter).Length > 16) heroName = heroName.Split(' ')[0];
            string botName = namePrefix + " " + heroName + " " + s_Counter;

            var go = Object.Instantiate(prefab, new Vector3(0f, 4f, 0f), Quaternion.identity);
            var player = go.GetComponent<PlayerNetwork>();
            player.ConfigureAsBot(botName, hero, difficulty);
            go.GetComponent<NetworkObject>().Spawn(true);
            return player;
        }

        /// <summary>Host: remove o bot mais recente.</summary>
        public static bool RemoveBot()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return false;

            PlayerNetwork last = null;
            foreach (var p in PlayerNetwork.All)
                if (p != null && p.IsSpawned && p.IsBot && (last == null || p.Id > last.Id))
                    last = p;
            if (last == null) return false;

            last.NetworkObject.Despawn(true);
            return true;
        }

        public static void RemoveAll()
        {
            for (int i = 0; i < MaxTotal && RemoveBot(); i++) { }
        }

        /// <summary>Aplica a dificuldade atual a todos os bots existentes.</summary>
        public static void ApplyDifficulty()
        {
            foreach (var p in PlayerNetwork.All)
                if (p != null && p.Bot != null) p.Bot.SetDifficulty(Difficulty);
        }

        public static string DifficultyLabel(BotDifficulty d)
        {
            switch (d)
            {
                case BotDifficulty.Facil: return "Easy";
                case BotDifficulty.Dificil: return "Hard";
                default: return "Normal";
            }
        }
    }
}
