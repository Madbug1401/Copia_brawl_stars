using Unity.Netcode;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>Quanta ajuda o jogo dá para encontrar a gema.</summary>
    public enum LostGemDifficulty : byte { Easy, Normal, Hard }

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

        /// <summary>Duração da partida em minutos (a maior coleção vence no fim do tempo).</summary>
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

        // Pontos de recolha no chão junto dos equipamentos do modelo NOS Zona (coordenadas Unity).
        public readonly struct HidingSpot
        {
            public readonly string clue;
            public readonly Vector3 position;

            public HidingSpot(float x, float z, string clue, float height = 0.6f)
            {
                this.clue = clue;
                position = new Vector3(x, height, z);
            }
        }

        public readonly struct Discovery
        {
            public readonly string name, fact;
            public readonly HidingSpot[] spots;

            public Discovery(string name, string fact, params HidingSpot[] spots)
            {
                this.name = name;
                this.fact = fact;
                this.spots = spots;
            }
        }

        public static readonly Discovery[] Discoveries =
        {
            new Discovery("Praça Smart", "O telemóvel comunitário da praça mostra como partilhar notícias num espaço público.",
                new HidingSpot(88.60f, -146.60f, "Onde se leem notícias na praça? Procura o telemóvel gigante."),
                new HidingSpot(107.83f, -152.84f, "Sobe ao palco. De onde verias o público se fosses atuar?", 1.8f),
                new HidingSpot(79.83f, -127.10f, "Na entrada da praça, procura o painel ao lado dos ecopontos.")),
            new Discovery("Pedonal ODS", "Os painéis da rua apresentam os Objetivos de Desenvolvimento Sustentável.",
                new HidingSpot(-42.28f, 58.72f, "Qual dos painéis fala de cidades sustentáveis? Procura o número 11."),
                new HidingSpot(0.08f, -4.38f, "Que objetivo fala de educação de qualidade? Segue a pedonal até ao painel 4."),
                new HidingSpot(-75.15f, 107.71f, "Vai até ao painel 17, sobre parcerias. Fica perto de um portal.")),
            new Discovery("Bicicletas partilhadas", "Uma estação partilhada permite usar uma bicicleta sem precisar de ter uma própria.",
                new HidingSpot(63.50f, -87.57f, "Na estação perto da praça, procura as rodas das bicicletas alinhadas."),
                new HidingSpot(65.53f, -95.91f, "Onde consultarias as instruções da estação? Procura o painel na ponta da fila de bicicletas."),
                new HidingSpot(55.20f, -72.20f, "Da estação de bicicletas perto da praça, segue até ao abrigo onde podes trocar de transporte.")),
            new Discovery("Paragem de autocarro", "Um painel na paragem pode informar quem espera sobre a próxima ligação.",
                new HidingSpot(-111.48f, -4.21f, "Na paragem do lado oposto à praça, procura o ecrã que informa os passageiros."),
                new HidingSpot(-101.63f, -8.35f, "Na paragem do lado oposto à praça, onde separarias as embalagens? Procura os recipientes coloridos."),
                new HidingSpot(-131.70f, -12.81f, "A partir do abrigo, afasta-te dos ecopontos. Procura o primeiro candeeiro desse lado.")),
            new Discovery("Carregamento elétrico", "Neste modelo, o posto fica junto ao lugar onde o veículo estaciona para carregar.",
                new HidingSpot(150.35f, 50.55f, "No estacionamento junto ao parque, encontra o ecrã do posto de carregamento."),
                new HidingSpot(149.84f, 65.39f, "No estacionamento junto ao parque, contorna o carro amarelo e procura junto ao lugar dele."),
                new HidingSpot(161.80f, 58.05f, "Encontra o carro azul na fila junto ao carregamento elétrico. Espreita ao lado dele."))
        };

        // Dois bits por local. Uma única variável replica o sorteio completo, inclusive para quem entra a meio.
        readonly NetworkVariable<uint> m_LostGemLayout = new NetworkVariable<uint>();
        public HidingSpot RoundSpot(int location)
        {
            int index = (int)((m_LostGemLayout.Value >> (location * 2)) & 3u);
            return Discoveries[location].spots[index];
        }

        public const float LostGemPickupRadius = 1.9f;
        public readonly NetworkVariable<byte> LostGemDifficultyValue = new NetworkVariable<byte>();
        public readonly NetworkVariable<bool> LostGemCombat = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> LostGemRound = new NetworkVariable<int>();
        public bool IsLostGem => IsSpawned && Mode.Value == GameMode.LostGem;
        public bool LostGemPeaceful => Mode.Value == GameMode.LostGem && !LostGemCombat.Value;

        public static int DiscoveryCount(byte mask)
        {
            int count = 0;
            for (int i = 0; i < Discoveries.Length; i++)
                if ((mask & (1 << i)) != 0) count++;
            return count;
        }

        void ServerLostGemStart()
        {
            LostGemDifficultyValue.Value = (byte)MenuLostGemDifficulty;
            LostGemCombat.Value = MenuLostGemCombat;
            uint nextLayout = 0;
            for (int i = 0; i < Discoveries.Length; i++)
            {
                int count = Discoveries[i].spots.Length;
                int shift = i * 2;
                int choice;
                if (LostGemRound.Value == 0) choice = Random.Range(0, count);
                else
                {
                    int previous = (int)((m_LostGemLayout.Value >> shift) & 3u);
                    choice = Random.Range(0, count - 1);
                    if (choice >= previous) choice++;
                }
                nextLayout |= (uint)choice << shift;
            }
            m_LostGemLayout.Value = nextLayout;
            LostGemRound.Value++;
            foreach (var p in PlayerNetwork.All)
                if (p != null && p.IsSpawned) p.DiscoveryMask.Value = 0;
        }

        bool ServerLostGemUpdate()
        {
            if (NetworkManager.ServerTime.Time >= PhaseEndTime.Value) return false;
            PlayerNetwork winner = null;
            bool tied = false;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || !p.IsSpawned || p.IsBot || p.Health.IsDead) continue;
                for (int i = 0; i < Discoveries.Length; i++)
                {
                    int bit = 1 << i;
                    if ((p.DiscoveryMask.Value & bit) != 0 ||
                        (p.transform.position - RoundSpot(i).position).sqrMagnitude > LostGemPickupRadius * LostGemPickupRadius) continue;
                    p.DiscoveryMask.Value |= (byte)bit;
                    MatchStatsTracker.ServerOnObjective(p);
                    if (DiscoveryCount(p.DiscoveryMask.Value) == Discoveries.Length)
                    {
                        tied = winner != null;
                        winner = p;
                    }
                    break;
                }
            }
            if (winner == null) return false;
            if (tied) ServerEndDraw();
            else ServerEndMatch(winner);
            return true;
        }

        void ServerLostGemTimeout()
        {
            PlayerNetwork leader = null;
            int high = 0;
            bool tied = false;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || !p.IsSpawned || p.IsBot) continue;
                int count = DiscoveryCount(p.DiscoveryMask.Value);
                if (count > high) { high = count; leader = p; tied = false; }
                else if (count == high) tied = true;
            }
            if (leader != null && !tied) ServerEndMatch(leader);
            else ServerEndDraw();
        }
    }
}
