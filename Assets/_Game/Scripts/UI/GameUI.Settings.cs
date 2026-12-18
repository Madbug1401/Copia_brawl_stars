using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Página de definições: separadores à esquerda (GENERAL, CONTROLS, CONTROLLER, AUDIO, GRAPHICS), conteúdo à direita
    /// organizado em secções com linhas iguais (nome à esquerda, controlo à direita) e um rodapé com a mensagem e o
    /// botão de repor do separador. Todos os valores mudam logo e ficam guardados neste PC.
    /// </summary>
    public partial class GameUI
    {
        // ------------------------------------------------------------------ estilos

        float m_SetStyleScale = -1f;
        GUIStyle m_SetTitle, m_SetDesc, m_SetSection, m_SetRow, m_SetValue, m_SetHint;

        void EnsureSettingsStyles(float s)
        {
            if (m_SetTitle != null && Mathf.Approximately(m_SetStyleScale, s)) return;
            m_SetStyleScale = s;
            m_SetTitle = new GUIStyle(m_Big) { fontSize = Mathf.RoundToInt(28 * s), alignment = TextAnchor.MiddleLeft };
            m_SetDesc = new GUIStyle(m_Small) { wordWrap = true };
            m_SetDesc.normal.textColor = new Color(0.68f, 0.75f, 0.86f);
            m_SetSection = new GUIStyle(m_Small) { fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(14 * s) };
            m_SetSection.normal.textColor = MenuTheme.Cyan;
            m_SetRow = new GUIStyle(m_Label) { fontSize = Mathf.RoundToInt(17 * s), alignment = TextAnchor.MiddleLeft, wordWrap = false };
            m_SetValue = new GUIStyle(m_SetRow) { alignment = TextAnchor.MiddleRight };
            m_SetValue.normal.textColor = MenuTheme.Cyan;
            m_SetHint = new GUIStyle(m_Tiny) { wordWrap = true, fontStyle = FontStyle.Normal };
            m_SetHint.normal.textColor = new Color(0.62f, 0.7f, 0.8f);
        }

        static readonly Color SetOff = new Color(0.22f, 0.24f, 0.34f);
        static readonly Color SetOn = PanelBlue;

        struct SettingsTabInfo
        {
            public int id; public string title, description;
            public SettingsTabInfo(int id, string title, string description) { this.id = id; this.title = title; this.description = description; }
        }

        static readonly SettingsTabInfo[] s_SettingsTabs =
        {
            new SettingsTabInfo(SettingsTabProfile, "GENERAL", "Your player name and how the mouse feels."),
            new SettingsTabInfo(SettingsTabControls, "CONTROLS", "Click an action, then press the new key or mouse button."),
            new SettingsTabInfo(SettingsTabController, "CONTROLLER", "PlayStation controller: sticks and buttons."),
            new SettingsTabInfo(SettingsTabAudio, "AUDIO", "Game volume and proximity voice chat."),
            new SettingsTabInfo(SettingsTabGraphics, "GRAPHICS", "Quality, resolution and what the HUD shows."),
            new SettingsTabInfo(SettingsTabTouch, "TOUCH", "Phone controls: joystick, buttons, auto-fire and layout."),
        };

        /// <summary>O antigo separador GAMEPLAY faz agora parte de GENERAL.</summary>
        int VisibleSettingsTab => m_SettingsTab == SettingsTabGameplay ? SettingsTabProfile : m_SettingsTab;

        // ------------------------------------------------------------------ página

        void DrawSettingsMenu()
        {
            float s = Scale;
            EnsureSettingsStyles(s);
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.06f, 0.82f));

            float w = Mathf.Min(1120f * s, Screen.width - 40f * s);
            float h = Mathf.Min(740f * s, Screen.height - 40f * s);
            var area = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            InkPanel(area, PanelDark, 4f * s);

            float sideW = 240f * s;
            var side = new Rect(area.x + 18f * s, area.y + 18f * s, sideW, area.height - 36f * s);
            var content = new Rect(side.xMax + 26f * s, area.y + 18f * s, area.xMax - side.xMax - 44f * s, area.height - 36f * s);
            // separador vertical entre a barra lateral e o conteúdo
            Fill(new Rect(side.xMax + 12f * s, area.y + 24f * s, Mathf.Max(1f, 1f * s), area.height - 48f * s), new Color(1f, 1f, 1f, 0.1f));

            int tab = VisibleSettingsTab;

            // ---------------- barra lateral: título, separadores e BACK
            GUILayout.BeginArea(side);
            GUILayout.Label("SETTINGS", m_SetTitle, GUILayout.Height(48f * s));
            GUILayout.Space(10f * s);
            foreach (var t in s_SettingsTabs)
            {
                if (LayoutButton(t.title, t.id == tab ? SetOn : SetOff, GUILayout.Height(50f * s)))
                    ChangeSettingsTab(t.id);
                GUILayout.Space(6f * s);
            }
            GUILayout.FlexibleSpace();
            if (LayoutButton("BACK", new Color(0.4f, 0.46f, 0.6f), GUILayout.Height(50f * s)))
                CloseSettings();
            GUILayout.EndArea();

            // ---------------- conteúdo
            var info = s_SettingsTabs[0];
            foreach (var t in s_SettingsTabs) if (t.id == tab) info = t;
            GUILayout.BeginArea(content);
            GUILayout.Label(info.title, m_SetTitle, GUILayout.Height(48f * s));
            GUILayout.Label(info.description, m_SetDesc);
            GUILayout.Space(6f * s);
            Divider(s, 0.14f);

            // Só desliza na vertical; a largura interior é fixa para nada passar da margem direita
            m_SetInnerW = content.width - 24f * s;
            m_SettingsScroll = GUILayout.BeginScrollView(m_SettingsScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(m_SetInnerW));
            if (tab == SettingsTabControls) DrawKeyboardSettings(s);
            else if (tab == SettingsTabController) DrawControllerTab(s);
            else if (tab == SettingsTabAudio) DrawAudioSettings(s);
            else if (tab == SettingsTabGraphics) DrawGraphicsSettings(s);
            else if (tab == SettingsTabTouch) DrawTouchTab(s);
            else DrawGeneralSettings(s);
            GUILayout.Space(10f * s);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();

            // rodapé: mensagem + repor (do separador aberto)
            Divider(s, 0.1f);
            GUILayout.BeginHorizontal(GUILayout.Height(48f * s));
            GUILayout.Label(m_SettingsMessage ?? "Changes are saved automatically.", m_SetHint, GUILayout.ExpandWidth(true), GUILayout.Height(44f * s));
            string reset = tab == SettingsTabControls ? "RESET CONTROLS" : tab == SettingsTabController ? "RESET BUTTONS" :
                tab == SettingsTabAudio ? "RESET AUDIO" : tab == SettingsTabGraphics ? null : tab == SettingsTabTouch ? "RESET LAYOUT" : "RESET SENSITIVITY";
            if (reset != null && LayoutButton(reset, new Color(0.75f, 0.45f, 0.2f), GUILayout.Width(230f * s), GUILayout.Height(44f * s)))
                ResetSettingsTab(tab);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            if (tab == SettingsTabControls) HandleBindingCapture();
            else if (tab == SettingsTabController) HandlePadCapture();
        }

        void ResetSettingsTab(int tab)
        {
            if (tab == SettingsTabTouch)
            {
                TouchControls.ResetLayout();
                m_SettingsMessage = "Default touch layout restored.";
                return;
            }
            if (tab == SettingsTabControls)
            {
                GameInputSettings.ResetBindings();
                m_CapturingBinding = false;
                m_SettingsMessage = "Default controls restored.";
            }
            else if (tab == SettingsTabController)
            {
                GamepadInput.ResetBindings();
                m_CapturingPad = false;
                m_SettingsMessage = "Default controller buttons restored.";
            }
            else if (tab == SettingsTabAudio)
            {
                GameSession.MasterVolume = 1f;
                GameSession.Muted = false;
                GameSession.VoiceVolume = 1f;
                m_SettingsMessage = "Audio restored.";
            }
            else
            {
                GameSession.Sensitivity = 2f;
                GameSession.AimSensitivity = 0.5f;
                GameSession.ScopeFieldOfView = GameSession.ScopeDefaultFov;
                m_SettingsMessage = "Sensitivity and zoom restored.";
            }
        }

        // ------------------------------------------------------------------ peças comuns

        float m_SetInnerW = 800f;
        static float SetLabelW(float s) => 260f * s;

        /// <summary>Linha fina (1 px), sem moldura.</summary>
        void Divider(float s, float alpha)
        {
            var r = GUILayoutUtility.GetRect(1f, Mathf.Max(1f, 1f * s), GUILayout.ExpandWidth(true));
            Fill(r, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>Linha com nome e ‹ valor ›. Devolve -1, 0 ou +1.</summary>
        int SetStepper(string label, string valueText, float s)
        {
            int step = 0;
            GUILayout.BeginHorizontal(GUILayout.Height(44f * s));
            GUILayout.Label(label, m_SetRow, GUILayout.Width(SetLabelW(s)), GUILayout.Height(44f * s));
            if (LayoutButton("‹", SetOff, GUILayout.Width(48f * s), GUILayout.Height(38f * s))) step = -1;
            GUILayout.Label(valueText, new GUIStyle(m_SetRow) { alignment = TextAnchor.MiddleCenter },
                GUILayout.ExpandWidth(true), GUILayout.Height(44f * s));
            if (LayoutButton("›", SetOff, GUILayout.Width(48f * s), GUILayout.Height(38f * s))) step = 1;
            GUILayout.EndHorizontal();
            return step;
        }

        void SetSection(string title, float s)
        {
            GUILayout.Space(16f * s);
            GUILayout.Label(title, m_SetSection);
            GUILayout.Space(2f * s);
            Divider(s, 0.08f);
            GUILayout.Space(4f * s);
        }

        /// <summary>Linha com nome, − / slider / + e o valor. Os botões − e + servem também o comando. Devolve o valor novo.</summary>
        float SetSlider(string label, float value, float min, float max, float step, string valueText, float s)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(44f * s));
            GUILayout.Label(label, m_SetRow, GUILayout.Width(SetLabelW(s)), GUILayout.Height(44f * s));
            if (LayoutButton("−", SetOff, GUILayout.Width(40f * s), GUILayout.Height(36f * s)))
                value = Mathf.Max(min, value - step);
            GUILayout.BeginVertical();
            GUILayout.Space(16f * s);
            float slid = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));
            GUILayout.EndVertical();
            if (!Mathf.Approximately(slid, value)) value = slid;
            if (LayoutButton("+", SetOff, GUILayout.Width(40f * s), GUILayout.Height(36f * s)))
                value = Mathf.Min(max, value + step);
            GUILayout.Label(valueText, m_SetValue, GUILayout.Width(86f * s), GUILayout.Height(44f * s));
            GUILayout.EndHorizontal();
            return Mathf.Clamp(value, min, max);
        }

        /// <summary>Linha com nome e escolhas lado a lado (a escolhida destacada). Devolve o índice escolhido.</summary>
        int SetChoice(string label, int current, float s, params string[] options)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(44f * s));
            GUILayout.Label(label, m_SetRow, GUILayout.Width(SetLabelW(s)), GUILayout.Height(44f * s));
            // Botões repartem o espaço que sobra, para a linha nunca passar da margem
            float per = Mathf.Max(40f * s, (m_SetInnerW - SetLabelW(s) - 8f * s * options.Length) / options.Length);
            for (int i = 0; i < options.Length; i++)
                if (LayoutButton(options[i], i == current ? SetOn : SetOff, GUILayout.Width(per), GUILayout.Height(38f * s)))
                    current = i;
            GUILayout.EndHorizontal();
            return current;
        }

        bool SetOnOff(string label, bool value, float s) => SetChoice(label, value ? 1 : 0, s, "OFF", "ON") == 1;

        void SetHint(string text, float s)
        {
            GUILayout.Label(text, m_SetHint);
            GUILayout.Space(2f * s);
        }

        bool BindingRow(string label, string binding, bool capturing, float s)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(42f * s));
            GUILayout.Label(label, m_SetRow, GUILayout.ExpandWidth(true), GUILayout.Height(42f * s));
            bool clicked = LayoutButton(capturing ? "PRESS..." : binding, capturing ? new Color(0.86f, 0.61f, 0.15f) : new Color(0.28f, 0.36f, 0.56f),
                GUILayout.Width(220f * s), GUILayout.Height(36f * s));
            GUILayout.EndHorizontal();
            return clicked;
        }

        // ------------------------------------------------------------------ GENERAL (perfil + rato + mira do Lince)

        void DrawGeneralSettings(float s)
        {
            SetSection("PROFILE", s);
            GUILayout.BeginHorizontal(GUILayout.Height(46f * s));
            GUILayout.Label("Player name", m_SetRow, GUILayout.Width(SetLabelW(s)), GUILayout.Height(46f * s));
            GUI.SetNextControlName("profile_name");
            m_Name = GUILayout.TextField(m_Name ?? "", 16, m_Field, GUILayout.Height(42f * s), GUILayout.ExpandWidth(true));
            if (LayoutButton("SAVE", SetOn, GUILayout.Width(110f * s), GUILayout.Height(42f * s)))
            {
                SaveProfileName();
                GUI.FocusControl(null);
                m_SettingsMessage = "Name saved: " + m_Name + (m_InGame ? " (applies next match)." : ".");
            }
            GUILayout.EndHorizontal();
            SetHint("Other players see this name in the scoreboard and above your character.", s);

            SetSection("MOUSE", s);
            float v = SetSlider("Mouse sensitivity", GameSession.Sensitivity, 0.2f, 8f, 0.1f, GameSession.Sensitivity.ToString("0.0"), s);
            if (!Mathf.Approximately(v, GameSession.Sensitivity)) GameSession.Sensitivity = v;

            SetSection("LINCE SCOPE", s);
            v = SetSlider("Aim sensitivity", GameSession.AimSensitivity, 0.2f, 1f, 0.05f, GameSession.AimSensitivity.ToString("0.00"), s);
            if (!Mathf.Approximately(v, GameSession.AimSensitivity)) GameSession.AimSensitivity = v;
            v = SetSlider("Zoom (field of view)", GameSession.ScopeFieldOfView, GameSession.ScopeMinFov, GameSession.ScopeMaxFov, 1f,
                Mathf.RoundToInt(GameSession.ScopeFieldOfView) + "°", s);
            if (!Mathf.Approximately(v, GameSession.ScopeFieldOfView)) GameSession.ScopeFieldOfView = v;
        }

        /// <summary>Guarda o nome do perfil (vazio volta ao nome anterior).</summary>
        void SaveProfileName()
        {
            var n = (m_Name ?? "").Trim();
            if (n.Length == 0) { m_Name = GameSession.LocalName; return; }
            GameSession.LocalName = n;
            m_Name = GameSession.LocalName;
        }

        // ------------------------------------------------------------------ CONTROLS (teclado e rato)

        static readonly GameAction[] s_MoveActions =
        {
            GameAction.MoveForward, GameAction.MoveBackward, GameAction.MoveLeft, GameAction.MoveRight,
            GameAction.Jump, GameAction.Sprint, GameAction.Crouch, GameAction.LeanLeft, GameAction.LeanRight,
        };
        static readonly GameAction[] s_CombatActions =
        {
            GameAction.Fire, GameAction.Aim, GameAction.Melee, GameAction.Super, GameAction.ThermalScope, GameAction.Interact,
        };
        static readonly GameAction[] s_OtherActions = { GameAction.PushToTalk, GameAction.Scoreboard, GameAction.Pause };

        void DrawKeyboardSettings(float s)
        {
            SetSection("MOVEMENT", s);
            foreach (var a in s_MoveActions) DrawBindingRow(a, s);
            bool lean = SetChoice("Lean mode", GameSession.LeanToggle ? 1 : 0, s, "HOLD", "TOGGLE") == 1;
            if (lean != GameSession.LeanToggle) GameSession.LeanToggle = lean;

            SetSection("COMBAT", s);
            foreach (var a in s_CombatActions) DrawBindingRow(a, s);
            bool aim = SetChoice("Aim mode (Lince scope)", GameSession.AimToggle ? 1 : 0, s, "HOLD", "TOGGLE") == 1;
            if (aim != GameSession.AimToggle) GameSession.AimToggle = aim;

            SetSection("VOICE AND MENUS", s);
            foreach (var a in s_OtherActions) DrawBindingRow(a, s);
        }

        void DrawBindingRow(GameAction action, float s)
        {
            bool capturing = m_CapturingBinding && m_CapturingAction == action;
            if (BindingRow(ActionLabel(action), GameInputSettings.BindingLabel(action), capturing, s))
            {
                m_CapturingAction = action;
                m_CapturingBinding = true;
                m_CaptureStartFrame = Time.frameCount;
                m_SettingsMessage = "Press a key or mouse button for \"" + ActionLabel(action) + "\".";
            }
        }

        // ------------------------------------------------------------------ CONTROLLER

        static string PadActionLabel(string id)
        {
            switch (id)
            {
                case GamepadInput.ZoomInId: return "Zoom in (Lince, while aiming)";
                case GamepadInput.ZoomOutId: return "Zoom out (Lince, while aiming)";
                case GamepadInput.SprintId: return "Sprint (click to toggle)";
                default:
                    return System.Enum.TryParse<GameAction>(id, out var a) ? ActionLabel(a) : id;
            }
        }

        void DrawControllerTab(float s)
        {
            bool connected = GamepadInput.Connected;
            SetSection("STATUS", s);
            SetHint(connected ? "Connected: " + GamepadInput.Name
                : "No controller detected. PS5 DualSense / PS4 DualShock: USB cable, or Bluetooth (hold CREATE/SHARE + PS until the light flashes).", s);
            bool on = SetOnOff("Use controller", GameSession.ControllerEnabled, s);
            if (on != GameSession.ControllerEnabled) GameSession.ControllerEnabled = on;
            bool inv = SetOnOff("Invert Y (look up/down)", GameSession.ControllerInvertY, s);
            if (inv != GameSession.ControllerInvertY) GameSession.ControllerInvertY = inv;
            if (connected) SetHint("Live test → " + GamepadInput.DebugReadout(), s);

            SetSection("STICKS", s);
            float v = SetSlider("Look sensitivity (R)", GameSession.ControllerLookSensitivity, 0.3f, 3f, 0.1f, GameSession.ControllerLookSensitivity.ToString("0.0"), s);
            if (!Mathf.Approximately(v, GameSession.ControllerLookSensitivity)) GameSession.ControllerLookSensitivity = Mathf.Round(v * 100f) / 100f;
            v = SetSlider("Move sensitivity (L)", GameSession.ControllerMoveSensitivity, 0.5f, 2f, 0.1f, GameSession.ControllerMoveSensitivity.ToString("0.0"), s);
            if (!Mathf.Approximately(v, GameSession.ControllerMoveSensitivity)) GameSession.ControllerMoveSensitivity = Mathf.Round(v * 100f) / 100f;
            v = SetSlider("Dead zone (R)", GameSession.ControllerDeadZoneR, 0.02f, 0.5f, 0.02f, GameSession.ControllerDeadZoneR.ToString("0.00"), s);
            if (!Mathf.Approximately(v, GameSession.ControllerDeadZoneR)) GameSession.ControllerDeadZoneR = Mathf.Round(v * 100f) / 100f;
            v = SetSlider("Dead zone (L)", GameSession.ControllerDeadZoneL, 0.02f, 0.5f, 0.02f, GameSession.ControllerDeadZoneL.ToString("0.00"), s);
            if (!Mathf.Approximately(v, GameSession.ControllerDeadZoneL)) GameSession.ControllerDeadZoneL = Mathf.Round(v * 100f) / 100f;

            SetSection("BUTTONS", s);
            SetHint("Click an action, then press a button on the controller. Buttons already in use are swapped.", s);
            foreach (var id in GamepadInput.BindableIds)
            {
                bool capturing = m_CapturingPad && m_CapturingPadId == id;
                if (BindingRow(PadActionLabel(id), GamepadInput.ButtonLabel(GamepadInput.GetBinding(id)), capturing, s))
                {
                    if (!connected) m_SettingsMessage = "Connect the controller first.";
                    else
                    {
                        m_CapturingPad = true;
                        m_CapturingPadId = id;
                        m_PadCaptureFrame = Time.frameCount;
                        m_SettingsMessage = "Press a controller button for \"" + PadActionLabel(id) + "\".";
                    }
                }
            }
            bool aim = SetChoice("Aim mode (Lince scope)", GameSession.AimToggle ? 1 : 0, s, "HOLD", "TOGGLE") == 1;
            if (aim != GameSession.AimToggle) GameSession.AimToggle = aim;
            bool lean = SetChoice("Lean mode", GameSession.LeanToggle ? 1 : 0, s, "HOLD", "TOGGLE") == 1;
            if (lean != GameSession.LeanToggle) GameSession.LeanToggle = lean;
        }

        void HandlePadCapture()
        {
            if (!m_CapturingPad || Event.current.type != EventType.Repaint) return;
            // Escape cancela
            if (GameInputSettings.WasPressedThisFrame(KeyCode.Escape)) { m_CapturingPad = false; m_SettingsMessage = "Cancelled."; return; }
            if (Time.frameCount <= m_PadCaptureFrame + 1) return;
            var b = GamepadInput.AnyPressed();
            if (b == PadButton.None) return;
            if (b == PadButton.Options && m_CapturingPadId != "Pause" && GamepadInput.GetBinding("Pause") == PadButton.Options)
            {
                m_SettingsMessage = "Options is the pause button. Choose another one (or change Pause first).";
                return;
            }
            var swapped = GamepadInput.SetBinding(m_CapturingPadId, b);
            m_SettingsMessage = swapped != null
                ? PadActionLabel(m_CapturingPadId) + ": " + GamepadInput.ButtonLabel(b) + " (swapped with " + PadActionLabel(swapped) + ")."
                : PadActionLabel(m_CapturingPadId) + ": " + GamepadInput.ButtonLabel(b) + ".";
            m_CapturingPad = false;
        }

        // ------------------------------------------------------------------ AUDIO

        void DrawAudioSettings(float s)
        {
            SetSection("SOUND", s);
            float v = SetSlider("Master volume", GameSession.MasterVolume, 0f, 1f, 0.05f, Mathf.RoundToInt(GameSession.MasterVolume * 100f) + "%", s);
            if (!Mathf.Approximately(v, GameSession.MasterVolume)) GameSession.MasterVolume = v;
            bool mute = SetOnOff("Mute", GameSession.Muted, s);
            if (mute != GameSession.Muted) GameSession.Muted = mute;

            SetSection("PROXIMITY VOICE CHAT", s);
            var mode = GameSession.VoiceMode;
            int pick = SetChoice("Voice chat", mode == VoiceMode.PushToTalk ? 0 : mode == VoiceMode.Automatic ? 1 : 2, s, "PUSH TO TALK", "AUTOMATIC", "OFF");
            var picked = pick == 0 ? VoiceMode.PushToTalk : pick == 1 ? VoiceMode.Automatic : VoiceMode.Off;
            if (picked != mode) GameSession.VoiceMode = mode = picked;

            if (mode == VoiceMode.PushToTalk)
                SetHint("Hold [" + GameInputSettings.BindingLabel(GameAction.PushToTalk) + "] to talk.", s);
            else if (mode == VoiceMode.Automatic)
            {
                v = SetSlider("Mic sensitivity", GameSession.VoiceSensitivity, 0f, 1f, 0.05f, Mathf.RoundToInt(GameSession.VoiceSensitivity * 100f) + "%", s);
                if (!Mathf.Approximately(v, GameSession.VoiceSensitivity)) GameSession.VoiceSensitivity = v;
                if (VoiceMic.IsRecording)
                {
                    // medidor: barra = nível atual do micro, traço = limiar de ativação
                    var bar = GUILayoutUtility.GetRect(10f, 12f * s, GUILayout.ExpandWidth(true));
                    Panel(bar, new Color(0f, 0f, 0f, 0.5f));
                    float scale = 1f / 0.12f;
                    bool over = VoiceMic.Rms >= GameSession.VoiceActivationThreshold;
                    Panel(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(VoiceMic.Rms * scale), bar.height), over ? new Color(0.35f, 1f, 0.5f) : new Color(0.6f, 0.65f, 0.75f));
                    float tx = bar.x + bar.width * Mathf.Clamp01(GameSession.VoiceActivationThreshold * scale);
                    Panel(new Rect(tx - 1f, bar.y - 2f, 2f, bar.height + 4f), Color.white);
                    SetHint("Speak normally: the bar should pass the white line only when you talk.", s);
                }
                else SetHint("Transmits automatically when you speak. Join a match to see the microphone meter.", s);
            }
            else SetHint("Voice chat is off: you don't transmit and don't hear other players.", s);

            if (mode != VoiceMode.Off)
            {
                v = SetSlider("Voices volume", GameSession.VoiceVolume, 0f, 1f, 0.05f, Mathf.RoundToInt(GameSession.VoiceVolume * 100f) + "%", s);
                if (!Mathf.Approximately(v, GameSession.VoiceVolume)) GameSession.VoiceVolume = v;
            }
            SetHint("Players hear you up to " + Mathf.RoundToInt(VoicePlayback.MaxDistance) + " m away (allies and enemies). Use headphones to avoid echo.  ·  " +
                (VoiceMic.Available ? "Microphone: " + (VoiceMic.DeviceName ?? "default") : "No microphone detected."), s);
        }

        // ------------------------------------------------------------------ GRAPHICS

        int m_GfxResIndex = -1;
        bool m_GfxWindowed;
        List<Vector2Int> m_GfxResolutions;

        void DrawGraphicsSettings(float s)
        {
            if (m_GfxResIndex < 0 || m_GfxResolutions == null)
            {
                m_GfxResolutions = GraphicsOptions.AvailableResolutions();
                m_GfxResIndex = Mathf.Max(0, m_GfxResolutions.IndexOf(GraphicsOptions.SavedResolution));
                m_GfxWindowed = GraphicsOptions.Windowed;
            }
            var names = GraphicsOptions.QualityNames;
            int current = GraphicsOptions.Quality;

            SetSection("QUALITY", s);
            int qs = SetStepper("Quality preset", names[current].ToUpperInvariant() + "   (" + (current + 1) + "/" + names.Length + ")", s);
            int q = Mathf.Clamp(current + qs, 0, names.Length - 1);
            if (q != current) GraphicsOptions.Quality = current = q;
            SetHint("Lower quality = more FPS on weaker PCs (fewer shadows, lights and effects). Applies immediately.", s);

            SetSection("DISPLAY", s);
            m_GfxResIndex = Mathf.Clamp(m_GfxResIndex, 0, m_GfxResolutions.Count - 1);
            var res = m_GfxResolutions[m_GfxResIndex];
            var native = GraphicsOptions.Native;
            int rs = SetStepper("Resolution", res.x + " × " + res.y + (res == native ? "  (native)" : ""), s);
            m_GfxResIndex = Mathf.Clamp(m_GfxResIndex + rs, 0, m_GfxResolutions.Count - 1);
            m_GfxWindowed = SetChoice("Window mode", m_GfxWindowed ? 1 : 0, s, "FULLSCREEN", "WINDOWED") == 1;
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (LayoutButton("APPLY DISPLAY", SetOn, GUILayout.Width(220f * s), GUILayout.Height(40f * s)))
            {
                GraphicsOptions.SetDisplay(res, m_GfxWindowed);
                m_SettingsMessage = Application.isEditor
                    ? "Saved. Resolution changes only take effect in the built game."
                    : "Display set to " + res.x + " × " + res.y + (m_GfxWindowed ? " (windowed)." : ".");
            }
            GUILayout.EndHorizontal();
            SetHint("Lower resolution = more FPS. The image is stretched to fill the screen.", s);

            SetSection("HUD", s);
            bool ping = SetOnOff("Show ping", GraphicsOptions.ShowPing, s);
            if (ping != GraphicsOptions.ShowPing) GraphicsOptions.ShowPing = ping;
            bool fps = SetOnOff("Show FPS", GraphicsOptions.ShowFps, s);
            if (fps != GraphicsOptions.ShowFps) GraphicsOptions.ShowFps = fps;
            SetHint("Now: " + Screen.width + " × " + Screen.height + "  ·  " + Mathf.RoundToInt(GraphicsOptions.Fps) + " FPS  ·  " + names[current], s);
        }

        // ------------------------------------------------------------------ TOUCH (controlos táteis, telemóvel)

        /// <summary>Aba TOUCH: ligar os controlos táteis, olhar, disparo, joystick, tamanho/opacidade e editor da disposição.</summary>
        void DrawTouchTab(float s)
        {
            SetHint(TouchControls.Active ? "Touch controls are active." :
                "Touch controls are off on this device (they turn on by themselves on phones). ON lets you test them with the mouse.", s);

            SetSection("CONTROLS", s);
            int mode = SetChoice("Touch controls", TouchControls.ControlMode == TouchControls.Mode.On ? 1 : TouchControls.ControlMode == TouchControls.Mode.Off ? 2 : 0, s, "AUTO", "ON", "OFF");
            var picked = mode == 1 ? TouchControls.Mode.On : mode == 2 ? TouchControls.Mode.Off : TouchControls.Mode.Auto;
            if (picked != TouchControls.ControlMode) TouchControls.ControlMode = picked;

            SetSection("LOOK AND FIRE", s);
            float look = SetSlider("Look sensitivity", TouchControls.LookSensitivity, 0.2f, 4f, 0.1f, TouchControls.LookSensitivity.ToString("0.00"), s);
            if (!Mathf.Approximately(look, TouchControls.LookSensitivity)) TouchControls.LookSensitivity = look;
            bool inv = SetChoice("Vertical look", TouchControls.InvertY ? 1 : 0, s, "NORMAL", "INVERTED") == 1;
            if (inv != TouchControls.InvertY) TouchControls.InvertY = inv;
            bool auto = SetChoice("Fire mode", TouchControls.AutoFire ? 1 : 0, s, "MANUAL", "AUTO-FIRE") == 1;
            if (auto != TouchControls.AutoFire) TouchControls.AutoFire = auto;
            SetHint("Auto-fire shoots by itself while the crosshair is on an enemy in range. The FIRE buttons still work.", s);
            bool aim = SetChoice("Aim button (ADS)", GameSession.AimToggle ? 1 : 0, s, "HOLD", "TOGGLE") == 1;
            if (aim != GameSession.AimToggle) GameSession.AimToggle = aim;

            SetSection("BUTTONS", s);
            bool floating = SetChoice("Joystick", TouchControls.FloatingStick ? 1 : 0, s, "FIXED", "FLOATING") == 1;
            if (floating != TouchControls.FloatingStick) TouchControls.FloatingStick = floating;
            SetHint("Push the joystick past its top edge to sprint. Crouch while sprinting to slide.", s);
            float size = SetSlider("Button size", TouchControls.GlobalScale, 0.6f, 1.6f, 0.05f, Mathf.RoundToInt(TouchControls.GlobalScale * 100f) + "%", s);
            if (!Mathf.Approximately(size, TouchControls.GlobalScale)) TouchControls.GlobalScale = size;
            float alpha = SetSlider("Button opacity", TouchControls.Opacity, 0.2f, 1f, 0.05f, Mathf.RoundToInt(TouchControls.Opacity * 100f) + "%", s);
            if (!Mathf.Approximately(alpha, TouchControls.Opacity)) TouchControls.Opacity = alpha;

            GUILayout.Space(10f * s);
            if (LayoutButton("EDIT LAYOUT", SetOn, GUILayout.Height(44f * s)))
            {
                // o editor ocupa o ecrã inteiro; ao sair volta a esta aba
                m_SettingsOpen = false;
                TouchControls.BeginEditing(() => { OpenSettings(); m_SettingsTab = SettingsTabTouch; });
            }
        }
    }
}
