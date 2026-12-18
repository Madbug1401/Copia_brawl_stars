using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Menu online → «Jogos públicos» (lista de salas públicas) e «Criar sala pública».
    /// Tudo o resto reaproveita o fluxo das salas online: criar uma sala pública abre o mesmo ecrã de configuração
    /// (modo · mapa · personagem) e cria a mesma sala Relay; entrar numa sala pública abre o mesmo ecrã de entrada
    /// (personagem → JOIN MATCH) com o código que vem do cartaz público, sem o jogador o escrever.
    /// A descoberta e as verificações de privacidade estão em <see cref="PublicRooms"/>.
    /// </summary>
    public partial class GameUI
    {
        bool m_MPublicOpen;             // lista de jogos públicos aberta
        bool m_MCreatePublic;           // o ecrã de configuração online vai criar uma sala pública
        string m_PublicJoinName = "";   // nome da sala pública escolhida (vazio = entrada privada por código)
        string m_PublicSelId = "";      // cartaz selecionado na lista
        string m_PublicMsg = "";
        bool m_PublicChecking;
        Vector2 m_PublicScroll;

        const float PublicSectionHeight = 128f;

        /// <summary>Secção acrescentada no fim do painel PLAY ONLINE (por baixo de tudo o que já existia).</summary>
        void DrawOnlinePublicSection(float x, float w, float y)
        {
            MFill(new Rect(x, y + 10 * K, w * 0.3f, 1.5f * K), Fade(MCyanDim, 1f));
            MFill(new Rect(x + w * 0.7f, y + 10 * K, w * 0.3f, 1.5f * K), Fade(MCyanDim, 1f));
            MText(new Rect(x, y, w, 22 * K), "PÚBLICO", m_MT14, MMuted);
            y += 32 * K;
            float half = (w - 10 * K) / 2f;
            if (MenuButton(new Rect(x, y, half, 50 * K), "Jogos públicos", 1210, MBtn.Normal, false, m_MT14) == MClick.Clicked)
                OpenPublicBrowser();
            if (MenuButton(new Rect(x + half + 10 * K, y, half, 50 * K), "Criar sala pública", 1211, MBtn.Primary, false, m_MT14) == MClick.Clicked)
            {
                m_MOnlineOpen = false;
                OpenSetup(SetupContext.Online, true);
            }
            y += 56 * K;
            MText(new Rect(x, y, w, 34 * K), "Qualquer jogador encontra a sala na lista e entra sem código.", m_MT12, MMuted, TextAnchor.UpperCenter, true);
        }

        void OpenPublicBrowser()
        {
            m_MOnlineOpen = false;
            m_MPublicOpen = true;
            m_PublicMsg = "";
            m_PublicSelId = "";
            PublicRooms.Refresh();
        }

        /// <summary>Lista de jogos públicos (por cima do menu principal).</summary>
        void DrawPublicBrowser()
        {
            MFill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.03f, 0.07f, 0.6f));
            float pw = Mathf.Min(Screen.width - 60 * K, 980 * K), ph = Mathf.Min(Screen.height - 80 * K, 600 * K);
            var r = new Rect((Screen.width - pw) / 2f, (Screen.height - ph) / 2f, pw, ph);
            DrawTechPanel(r, false);

            MText(new Rect(r.x + 24 * K, r.y + 14 * K, r.width - 48 * K, 34 * K), "JOGOS PÚBLICOS", m_MT20, MCyan, TextAnchor.MiddleLeft);
            if (MenuIconButton(new Rect(r.xMax - 44 * K, r.y + 14 * K, 30 * K, 30 * K), "×", 1220)) { ClosePublicBrowser(); return; }

            float x = r.x + 24 * K, w = r.width - 48 * K, y = r.y + 60 * K;
            // colunas: nome · jogadores · estado · mapa · modo
            float[] col = { 0f, 0.36f, 0.48f, 0.62f, 0.83f, 1f };
            string[] head = { "NOME", "JOGADORES", "ESTADO", "MAPA", "MODO" };
            for (int i = 0; i < head.Length; i++)
                MText(new Rect(x + col[i] * w + 8 * K, y, (col[i + 1] - col[i]) * w - 8 * K, 24 * K), head[i], m_MT12, MMuted, TextAnchor.MiddleLeft);
            y += 28 * K;
            MFill(new Rect(x, y, w, 1.5f * K), Fade(MCyanDim, 1f));
            y += 6 * K;

            float listH = r.yMax - 128 * K - y;
            var listRect = new Rect(x, y, w, listH);
            var rooms = PublicRooms.Rooms;
            if (rooms.Count == 0)
            {
                string empty = PublicRooms.Refreshing ? "A procurar salas públicas..." :
                    !string.IsNullOrEmpty(PublicRooms.ListError) ? PublicRooms.ListError :
                    "Não há salas públicas abertas neste momento.\nCria uma em «Criar sala pública» ou carrega em «Atualizar».";
                MText(listRect, empty, m_MT14, MMuted, TextAnchor.MiddleCenter, true);
            }
            else
            {
                float rowH = 40 * K;
                var content = new Rect(0, 0, w - 18 * K, rooms.Count * (rowH + 4 * K));
                m_PublicScroll = GUI.BeginScrollView(listRect, m_PublicScroll, content);
                for (int i = 0; i < rooms.Count; i++)
                {
                    var room = rooms[i];
                    var row = new Rect(0, i * (rowH + 4 * K), content.width, rowH);
                    bool sel = room.LobbyId == m_PublicSelId;
                    if (MenuButton(row, "", 1300 + i, room.CanJoin ? MBtn.Normal : MBtn.Muted, sel, m_MT14) != MClick.None)
                    {
                        m_PublicSelId = room.LobbyId;
                        m_PublicMsg = "";
                    }
                    Color c = room.CanJoin ? MWhite : new Color(0.7f, 0.75f, 0.85f, 0.85f);
                    string[] cells =
                    {
                        room.Name,
                        room.Players + "/" + room.MaxPlayers,
                        room.Version != Application.version ? "Outra versão" : room.StateLabel,
                        string.IsNullOrEmpty(room.Map) ? "—" : room.Map,
                        string.IsNullOrEmpty(room.Mode) ? "—" : room.Mode,
                    };
                    for (int k = 0; k < cells.Length; k++)
                    {
                        var cell = new Rect(row.x + col[k] * content.width + 12 * K, row.y, (col[k + 1] - col[k]) * content.width - 12 * K, rowH);
                        var cc = k == 2 && room.InMatch && room.CanJoin ? MCyan : c;
                        MText(cell, cells[k], m_MT14, cc, TextAnchor.MiddleLeft);
                    }
                }
                GUI.EndScrollView();
            }

            // rodapé: mensagem · Atualizar · Entrar
            float fy = r.yMax - 116 * K;
            string msg = m_PublicMsg;
            if (string.IsNullOrEmpty(msg) && ConnectionManager.Instance != null && !string.IsNullOrEmpty(m_PublicJoinName))
                msg = ConnectionManager.Instance.Status;   // a entrada anterior falhou (sala cheia/fechada)
            if (!string.IsNullOrEmpty(msg))
                MText(new Rect(x, fy, w, 36 * K), msg, m_MT12, new Color(1f, 0.75f, 0.65f), TextAnchor.MiddleCenter, true);
            fy += 44 * K;

            var sel2 = rooms.Find(rr => rr.LobbyId == m_PublicSelId);
            if (MenuButton(new Rect(x, fy, 200 * K, 52 * K), PublicRooms.Refreshing ? "A atualizar..." : "Atualizar", 1221,
                    PublicRooms.Refreshing ? MBtn.Disabled : MBtn.Normal, false, m_MT17) == MClick.Clicked)
            {
                m_PublicMsg = "";
                PublicRooms.Refresh();
            }
            bool canJoin = sel2 != null && sel2.CanJoin && !m_PublicChecking;
            string joinLabel = m_PublicChecking ? "A verificar..." : "Entrar";
            var res = MenuButton(new Rect(r.xMax - 24 * K - 240 * K, fy, 240 * K, 52 * K), joinLabel, 1222, canJoin ? MBtn.Coral : MBtn.Disabled, false, m_MT20);
            if (res == MClick.Clicked) JoinPublicAsync(sel2);
            else if (res == MClick.DisabledClicked && !m_PublicChecking)
                m_PublicMsg = sel2 == null ? "Escolhe uma sala da lista." :
                    sel2.IsFull ? "A sala está cheia." :
                    sel2.Version != Application.version ? "Esta sala usa outra versão do jogo." : "Esta partida não aceita novos jogadores.";
            if (PublicRooms.LastRefreshTime >= 0f && !PublicRooms.Refreshing)
                MText(new Rect(x + 210 * K, fy, w - 460 * K, 52 * K), rooms.Count + (rooms.Count == 1 ? " sala" : " salas"), m_MT12, MMuted, TextAnchor.MiddleLeft);
        }

        void ClosePublicBrowser()
        {
            m_MPublicOpen = false;
            m_PublicMsg = "";
        }

        /// <summary>«Entrar»: confirma no serviço que a sala ainda existe e tem lugar, e só então abre o ecrã de entrada.</summary>
        async void JoinPublicAsync(PublicRooms.RoomInfo room)
        {
            if (room == null || m_PublicChecking) return;
            m_PublicChecking = true;
            m_PublicMsg = "";
            try
            {
                var check = await PublicRooms.ValidateForJoin(room.LobbyId);
                if (this == null) return;
                if (!check.Ok) { m_PublicMsg = check.Message; return; }
                m_MPublicOpen = false;
                m_RoomCode = check.Room.Code;
                OpenSetup(SetupContext.OnlineJoin, false, check.Room.Name);
            }
            finally { m_PublicChecking = false; }
        }
    }
}
