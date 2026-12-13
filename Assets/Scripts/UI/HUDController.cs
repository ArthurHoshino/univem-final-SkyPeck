using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using BirdSimulator.Flight;
using BirdSimulator.Vision;
using BirdSimulator.Gameplay;

namespace BirdSimulator.UI
{
    /// <summary>
    /// Gerenciador de interface completo e interativo estilo SkyPeck:
    /// 1. TELA INICIAL PRÉ-VOO:
    ///    - Input para nome do piloto;
    ///    - Seleção de Dificuldade (Fácil 5m, Médio 3.5m, Difícil 2m);
    ///    - Visualização de recordes da dificuldade;
    ///    - Botão de Decolagem.
    /// 2. HUD EM VOO:
    ///    - Contador de frutas (🍎 0/16);
    ///    - Pontuação acumulada em tempo real;
    ///    - Contagem regressiva de tempo com alerta de urgência;
    ///    - Indicador visual dinâmico de Combo (streak) e barra de tempo restante;
    ///    - Status de voo e PiP da webcam.
    /// 3. TELA DE FIM DE VOO (Vitória ou Tempo Esgotado):
    ///    - Discriminação completa: Base + Combos + Bônus de Tempo;
    ///    - Posição no ranking da respectiva dificuldade;
    ///    - Tabela dos Top 5 recordes;
    ///    - Botão para jogar novamente.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Referências")]
        public BirdFlightController flightController;
        public BirdWebcamController webcamController;

        [Header("UI Canvas Opcional")]
        public Text appleCountText;
        public Text timerText;
        public GameObject webcamContainer;

        [Header("Configurações")]
        public bool showIMGUI = true;
        public KeyCode toggleCameraKey = KeyCode.H;

        // Créditos e Instituição
        private const string INSTITUTION_LABEL = "Univem - Ciência da Computação";
        private static readonly string[] CREATORS = new string[]
        {
            "Arthur Hoshino",
            "Fernando Isaac",
            "Guilherme Piantamar",
            "João Henrique",
            "Nikolas Dalton"
        };

        private enum PreGameTab { Info, Leaderboard, Credits }

        // Estado local de UI
        private string _playerNameInput = "Piloto 1";
        private GameDifficulty _selectedDifficulty = GameDifficulty.Facil;
        private PreGameTab _activePreGameTab = PreGameTab.Info;
        private Texture2D _panelBgTex;
        private Texture2D _buttonActiveTex;
        private Texture2D _buttonNormalTex;
        private Texture2D _comboBarTex;

        private void Start()
        {
            if (GameScoreManager.Instance != null)
            {
                _playerNameInput = GameScoreManager.Instance.currentPlayerName;
                _selectedDifficulty = GameScoreManager.Instance.currentDifficulty;
            }

            CreateSolidTextures();
        }

        private void CreateSolidTextures()
        {
            _panelBgTex = MakeSolidTex(2, 2, new Color(0.08f, 0.12f, 0.16f, 0.92f));
            _buttonNormalTex = MakeSolidTex(2, 2, new Color(0.20f, 0.28f, 0.36f, 0.90f));
            _buttonActiveTex = MakeSolidTex(2, 2, new Color(0.12f, 0.65f, 0.45f, 0.95f));
            _comboBarTex = MakeSolidTex(2, 2, new Color(1.0f, 0.65f, 0.10f, 0.90f));
        }

        private Texture2D MakeSolidTex(int width, int height, Color col)
        {
            Color[] pix = new Color[width * height];
            for (int i = 0; i < pix.Length; i++) pix[i] = col;
            Texture2D result = new Texture2D(width, height);
            result.SetPixels(pix);
            result.Apply();
            return result;
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleCameraKey))
            {
                if (webcamContainer != null)
                {
                    webcamContainer.SetActive(!webcamContainer.activeSelf);
                }
            }

            UpdateCanvasElements();
        }

        private void UpdateCanvasElements()
        {
            var gsm = GameScoreManager.Instance;
            if (gsm == null) return;

            if (appleCountText != null)
            {
                appleCountText.text = $"🍎 {gsm.collectedApples}/{gsm.totalApples}";
            }

            if (timerText != null)
            {
                int minutes = (int)(gsm.remainingTime / 60f);
                int seconds = (int)(gsm.remainingTime % 60f);
                timerText.text = $"⏱️ {minutes:D2}:{seconds:D2}";
            }
        }

        private void OnGUI()
        {
            if (!showIMGUI) return;

            var gsm = GameScoreManager.Instance;
            if (gsm == null) return;

            switch (gsm.CurrentState)
            {
                case GameState.PreGame_Setup:
                    DrawPreGameSetupScreen(gsm);
                    break;

                case GameState.InFlight:
                    DrawInFlightHUD(gsm);
                    break;

                case GameState.GameOver_Victory:
                case GameState.GameOver_Timeout:
                    DrawGameOverScreen(gsm);
                    break;
            }
        }

        // =========================================================================
        // 1. TELA DE ENTRADA PRÉ-VOO (Setup de Piloto e Dificuldade)
        // =========================================================================
        private void DrawPreGameSetupScreen(GameScoreManager gsm)
        {
            float panelW = 520f;
            float panelH = Mathf.Min(530f, Screen.height - 24f);
            float panelX = (Screen.width - panelW) * 0.5f;
            float panelY = (Screen.height - panelH) * 0.5f;

            GUIStyle panelStyle = new GUIStyle(GUI.skin.box);
            if (_panelBgTex != null) panelStyle.normal.background = _panelBgTex;
            panelStyle.padding = new RectOffset(20, 20, 20, 20);

            GUI.Box(new Rect(panelX, panelY, panelW, panelH), GUIContent.none, panelStyle);

            GUILayout.BeginArea(new Rect(panelX + 20, panelY + 14, panelW - 40, panelH - 24));

            // Título
            GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = 23;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.normal.textColor = new Color(0.20f, 0.90f, 0.65f);
            GUILayout.Label("🦅 SKYPECK: FLIGHT SIMULATOR", titleStyle);

            GUIStyle subStyle = new GUIStyle(GUI.skin.label);
            subStyle.fontSize = 12;
            subStyle.alignment = TextAnchor.MiddleCenter;
            subStyle.normal.textColor = new Color(0.80f, 0.85f, 0.90f);
            GUILayout.Label("Controle de Voo por Visão Computacional (Webcam)", subStyle);

            GUIStyle instHeaderStyle = new GUIStyle(GUI.skin.label);
            instHeaderStyle.fontSize = 12;
            instHeaderStyle.fontStyle = FontStyle.Bold;
            instHeaderStyle.alignment = TextAnchor.MiddleCenter;
            instHeaderStyle.normal.textColor = new Color(1.0f, 0.85f, 0.35f);
            GUILayout.Label($"🎓 {INSTITUTION_LABEL}", instHeaderStyle);
            GUILayout.Space(8);

            // Nome do Piloto
            GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 14;
            labelStyle.fontStyle = FontStyle.Bold;
            labelStyle.normal.textColor = Color.white;
            GUILayout.Label("Identificação do Piloto:", labelStyle);

            GUIStyle inputStyle = new GUIStyle(GUI.skin.textField);
            inputStyle.fontSize = 16;
            inputStyle.alignment = TextAnchor.MiddleLeft;
            inputStyle.fixedHeight = 32;
            _playerNameInput = GUILayout.TextField(_playerNameInput, 20, inputStyle);
            GUILayout.Space(10);

            // Escolha de Dificuldade
            GUILayout.Label("Escolha o Nível de Dificuldade:", labelStyle);
            GUILayout.BeginHorizontal();

            DrawDifficultyButton(GameDifficulty.Facil, "Fácil (5.0m)");
            DrawDifficultyButton(GameDifficulty.Medio, "Médio (3.5m)");
            DrawDifficultyButton(GameDifficulty.Dificil, "Difícil (2.0m)");

            GUILayout.EndHorizontal();
            GUILayout.Space(10);

            // Abas: Recordes e Créditos
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = (_activePreGameTab == PreGameTab.Leaderboard)
                ? new Color(0.20f, 0.65f, 0.85f)
                : new Color(0.32f, 0.38f, 0.45f);
            if (GUILayout.Button(_activePreGameTab == PreGameTab.Leaderboard ? "🏆 Ocultar Recordes" : "🏆 Ver Recordes", GUILayout.Height(28)))
            {
                _activePreGameTab = (_activePreGameTab == PreGameTab.Leaderboard) ? PreGameTab.Info : PreGameTab.Leaderboard;
            }

            GUI.backgroundColor = (_activePreGameTab == PreGameTab.Credits)
                ? new Color(0.20f, 0.65f, 0.85f)
                : new Color(0.32f, 0.38f, 0.45f);
            if (GUILayout.Button(_activePreGameTab == PreGameTab.Credits ? "👥 Ocultar Créditos" : "👥 Créditos", GUILayout.Height(28)))
            {
                _activePreGameTab = (_activePreGameTab == PreGameTab.Credits) ? PreGameTab.Info : PreGameTab.Credits;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            if (_activePreGameTab == PreGameTab.Leaderboard)
            {
                DrawMiniLeaderboard(_selectedDifficulty);
            }
            else if (_activePreGameTab == PreGameTab.Credits)
            {
                DrawCreditsPanel();
            }
            else
            {
                GUIStyle tipStyle = new GUIStyle(GUI.skin.label);
                tipStyle.fontSize = 12;
                tipStyle.normal.textColor = new Color(0.70f, 0.85f, 0.95f);
                GUILayout.Label($"ℹ️ Limite de tempo: {GetDifficultyTimeDesc(_selectedDifficulty)}.\n" +
                                "Colete as 16 frutas no ar antes do tempo esgotar!\n" +
                                "Bônus por pegar frutas em sequência (combo de 12s).", tipStyle);
            }

            GUILayout.FlexibleSpace();

            // Botão Iniciar Voo
            GUI.backgroundColor = new Color(0.18f, 0.85f, 0.45f);
            GUIStyle startBtnStyle = new GUIStyle(GUI.skin.button);
            startBtnStyle.fontSize = 18;
            startBtnStyle.fontStyle = FontStyle.Bold;
            if (GUILayout.Button("▶ DECOLAR (INICIAR VOO)", startBtnStyle, GUILayout.Height(44)))
            {
                gsm.StartFlight(_playerNameInput, _selectedDifficulty);
                if (flightController != null)
                {
                    flightController.ResetToSpawn();
                }
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(6);
            DrawCreditsFooter();

            GUILayout.EndArea();
        }

        private void DrawCreditsPanel()
        {
            GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
            headerStyle.fontSize = 13;
            headerStyle.fontStyle = FontStyle.Bold;
            headerStyle.normal.textColor = new Color(1.0f, 0.85f, 0.30f);
            GUILayout.Label($"Desenvolvido por ({INSTITUTION_LABEL}):", headerStyle);

            GUIStyle memberStyle = new GUIStyle(GUI.skin.label);
            memberStyle.fontSize = 12;
            memberStyle.normal.textColor = Color.white;
            for (int i = 0; i < CREATORS.Length; i++)
            {
                GUILayout.Label($"• {CREATORS[i]}", memberStyle);
            }
        }

        private void DrawCreditsFooter()
        {
            GUIStyle footerInstStyle = new GUIStyle(GUI.skin.label);
            footerInstStyle.fontSize = 11;
            footerInstStyle.fontStyle = FontStyle.Bold;
            footerInstStyle.alignment = TextAnchor.MiddleCenter;
            footerInstStyle.normal.textColor = new Color(0.75f, 0.88f, 0.84f);
            GUILayout.Label(INSTITUTION_LABEL, footerInstStyle);

            GUIStyle footerNamesStyle = new GUIStyle(GUI.skin.label);
            footerNamesStyle.fontSize = 10;
            footerNamesStyle.alignment = TextAnchor.MiddleCenter;
            footerNamesStyle.wordWrap = true;
            footerNamesStyle.normal.textColor = new Color(0.72f, 0.78f, 0.84f);
            GUILayout.Label(string.Join(" • ", CREATORS), footerNamesStyle);
        }

        private void DrawDifficultyButton(GameDifficulty diff, string label)
        {
            bool isSelected = _selectedDifficulty == diff;
            GUI.backgroundColor = isSelected ? new Color(0.15f, 0.75f, 0.50f) : new Color(0.35f, 0.40f, 0.48f);
            if (GUILayout.Button(label, GUILayout.Height(36)))
            {
                _selectedDifficulty = diff;
            }
            GUI.backgroundColor = Color.white;
        }

        private string GetDifficultyTimeDesc(GameDifficulty diff)
        {
            switch (diff)
            {
                case GameDifficulty.Facil: return "5 minutos (300 segundos)";
                case GameDifficulty.Medio: return "3.5 minutos (210 segundos)";
                case GameDifficulty.Dificil: return "2 minutos (120 segundos)";
                default: return "";
            }
        }

        private void DrawMiniLeaderboard(GameDifficulty diff)
        {
            var top = LeaderboardManager.Instance.GetTopScores(diff, 4);

            GUIStyle rankHeaderStyle = new GUIStyle(GUI.skin.label);
            rankHeaderStyle.fontSize = 12;
            rankHeaderStyle.fontStyle = FontStyle.Bold;
            rankHeaderStyle.normal.textColor = new Color(1.0f, 0.85f, 0.30f);
            GUILayout.Label($"Top Recordes - Modo {diff}:", rankHeaderStyle);

            if (top.Count == 0)
            {
                GUIStyle emptyStyle = new GUIStyle(GUI.skin.label);
                emptyStyle.fontSize = 11;
                emptyStyle.normal.textColor = Color.gray;
                GUILayout.Label("Nenhum recorde registrado nesta dificuldade ainda. Seja o primeiro!", emptyStyle);
            }
            else
            {
                GUIStyle rowStyle = new GUIStyle(GUI.skin.label);
                rowStyle.fontSize = 12;
                rowStyle.normal.textColor = Color.white;

                for (int i = 0; i < top.Count; i++)
                {
                    var e = top[i];
                    int m = (int)(e.remainingTime / 60f);
                    int s = (int)(e.remainingTime % 60f);
                    GUILayout.Label($"#{i + 1} {e.playerName} — {e.totalScore:N0} pts ({e.fruitsCollected}/{e.maxFruits} frutas, sobra: {m:D2}:{s:D2})", rowStyle);
                }
            }
        }

        // =========================================================================
        // 2. HUD EM VOO (Contador, Cronômetro, Combos, Pontuação)
        // =========================================================================
        private void DrawInFlightHUD(GameScoreManager gsm)
        {
            // 1. Contador de Frutas e Pontos (Canto Superior Esquerdo)
            GUIStyle appleStyle = new GUIStyle(GUI.skin.label);
            appleStyle.fontSize = 24;
            appleStyle.fontStyle = FontStyle.Bold;
            appleStyle.normal.textColor = Color.white;

            GUIStyle scoreStyle = new GUIStyle(GUI.skin.label);
            scoreStyle.fontSize = 16;
            scoreStyle.fontStyle = FontStyle.Bold;
            scoreStyle.normal.textColor = new Color(0.25f, 0.90f, 0.55f);

            // Sombra e texto
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.Label(new Rect(26, 26, 260, 35), $"🍎 {gsm.collectedApples}/{gsm.totalApples}", appleStyle);
            GUI.Label(new Rect(26, 61, 260, 25), $"PONTOS: {gsm.CurrentTotalScore:N0}", scoreStyle);

            GUI.color = Color.white;
            GUI.Label(new Rect(25, 25, 260, 35), $"🍎 {gsm.collectedApples}/{gsm.totalApples}", appleStyle);
            GUI.Label(new Rect(25, 60, 260, 25), $"PONTOS: {gsm.CurrentTotalScore:N0}", scoreStyle);

            // 2. Cronômetro Regressivo (Canto Superior Direito)
            float t = Mathf.Max(0f, gsm.remainingTime);
            int minutes = (int)(t / 60f);
            int seconds = (int)(t % 60f);

            Color timerCol = Color.white;
            if (t <= 30f)
            {
                // Pisca em vermelho nos últimos 30 segundos
                timerCol = (Mathf.Sin(Time.time * 8f) > 0f) ? new Color(1f, 0.2f, 0.2f) : Color.white;
            }
            else if (t <= 60f)
            {
                timerCol = new Color(1f, 0.85f, 0.2f); // Amarelo
            }

            GUIStyle timerStyle = new GUIStyle(GUI.skin.label);
            timerStyle.fontSize = 22;
            timerStyle.fontStyle = FontStyle.Bold;
            timerStyle.alignment = TextAnchor.UpperRight;
            timerStyle.normal.textColor = timerCol;

            GUIStyle diffTagStyle = new GUIStyle(GUI.skin.label);
            diffTagStyle.fontSize = 12;
            diffTagStyle.alignment = TextAnchor.UpperRight;
            diffTagStyle.normal.textColor = new Color(0.75f, 0.85f, 0.95f);

            GUI.Label(new Rect(Screen.width - 240, 25, 215, 35), $"⏱️ {minutes:D2}:{seconds:D2}", timerStyle);
            GUI.Label(new Rect(Screen.width - 240, 58, 215, 22), $"Modo: {gsm.currentDifficulty}", diffTagStyle);

            // 3. Indicador Dinâmico de Combo (Centro Superior)
            if (gsm.IsComboActive)
            {
                float comboBoxW = 320f;
                float comboBoxH = 50f;
                float comboX = (Screen.width - comboBoxW) * 0.5f;
                float comboY = 22f;

                GUIStyle comboStyle = new GUIStyle(GUI.skin.box);
                if (_panelBgTex != null) comboStyle.normal.background = _panelBgTex;
                GUI.Box(new Rect(comboX, comboY, comboBoxW, comboBoxH), GUIContent.none, comboStyle);

                // Texto de Combo
                GUIStyle comboTextStyle = new GUIStyle(GUI.skin.label);
                comboTextStyle.fontSize = 17;
                comboTextStyle.fontStyle = FontStyle.Bold;
                comboTextStyle.alignment = TextAnchor.MiddleCenter;
                comboTextStyle.normal.textColor = new Color(1.0f, 0.70f, 0.15f);

                string comboText = $"🔥 SEQUÊNCIA x{gsm.currentCombo}! (+{gsm.lastComboBonusAdded} pts)";
                GUI.Label(new Rect(comboX, comboY + 4, comboBoxW, 24), comboText, comboTextStyle);

                // Barra de Tempo Restante do Combo
                float barRatio = Mathf.Clamp01(gsm.comboTimer / gsm.comboWindowDuration);
                float barW = (comboBoxW - 20) * barRatio;
                if (_comboBarTex != null)
                {
                    GUI.DrawTexture(new Rect(comboX + 10, comboY + 30, barW, 10), _comboBarTex);
                }

                GUIStyle comboTimerStyle = new GUIStyle(GUI.skin.label);
                comboTimerStyle.fontSize = 11;
                comboTimerStyle.alignment = TextAnchor.MiddleRight;
                comboTimerStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(comboX, comboY + 28, comboBoxW - 14, 14), $"{gsm.comboTimer:F1}s", comboTimerStyle);
            }

            // 4. Status de Voo (Canto Inferior Esquerdo)
            if (flightController != null)
            {
                string state = flightController.IsDiving ? "<color=#00e5ff>Mergulhando (Asas Fechadas)</color>"
                             : (!flightController.IsGliding ? "<color=#ffea00>Impulso (Batendo Asas)</color>"
                             : "<color=#ffffff>Planando Suavemente</color>");

                GUIStyle statusStyle = new GUIStyle(GUI.skin.box);
                statusStyle.fontSize = 13;
                GUI.Label(new Rect(20, Screen.height - 45, 300, 30), $"Estado: {state}", statusStyle);
            }

            // 5. Marca d'água institucional discreta (parte inferior central, sem conflitar com status ou webcam)
            GUIStyle watermarkStyle = new GUIStyle(GUI.skin.label);
            watermarkStyle.fontSize = 12;
            watermarkStyle.fontStyle = FontStyle.Bold;
            watermarkStyle.alignment = TextAnchor.MiddleCenter;
            watermarkStyle.normal.textColor = new Color(1f, 1f, 1f, 0.65f);
            GUI.Label(new Rect((Screen.width - 320f) * 0.5f, Screen.height - 32f, 320f, 22f), INSTITUTION_LABEL, watermarkStyle);
        }

        // =========================================================================
        // 3. TELA DE FIM DE VOO (Resumo de Pontuação e Recordes)
        // =========================================================================
        private void DrawGameOverScreen(GameScoreManager gsm)
        {
            float panelW = 540f;
            float panelH = Mathf.Min(550f, Screen.height - 24f);
            float panelX = (Screen.width - panelW) * 0.5f;
            float panelY = (Screen.height - panelH) * 0.5f;

            GUIStyle panelStyle = new GUIStyle(GUI.skin.box);
            if (_panelBgTex != null) panelStyle.normal.background = _panelBgTex;
            panelStyle.padding = new RectOffset(25, 25, 20, 20);

            GUI.Box(new Rect(panelX, panelY, panelW, panelH), GUIContent.none, panelStyle);

            GUILayout.BeginArea(new Rect(panelX + 25, panelY + 18, panelW - 50, panelH - 36));

            bool isVictory = gsm.CurrentState == GameState.GameOver_Victory;

            GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
            headerStyle.fontSize = 22;
            headerStyle.fontStyle = FontStyle.Bold;
            headerStyle.alignment = TextAnchor.MiddleCenter;
            headerStyle.normal.textColor = isVictory ? new Color(1.0f, 0.85f, 0.20f) : new Color(1.0f, 0.40f, 0.35f);

            string title = isVictory ? "🏆 MISSÃO CUMPRIDA! 🏆" : "⏰ TEMPO LIMITE ESGOTADO!";
            GUILayout.Label(title, headerStyle);

            GUIStyle subTitle = new GUIStyle(GUI.skin.label);
            subTitle.fontSize = 13;
            subTitle.alignment = TextAnchor.MiddleCenter;
            subTitle.normal.textColor = Color.white;
            GUILayout.Label($"Piloto: <b>{gsm.currentPlayerName}</b> | Dificuldade: <b>{gsm.currentDifficulty}</b>", subTitle);
            GUILayout.Space(12);

            // Resumo Discriminado
            GUIStyle itemStyle = new GUIStyle(GUI.skin.label);
            itemStyle.fontSize = 14;
            itemStyle.normal.textColor = Color.white;

            int minutesLeft = (int)(gsm.remainingTime / 60f);
            int secondsLeft = (int)(gsm.remainingTime % 60f);

            GUILayout.Label($"🍎 Frutas Coletadas:  <b>{gsm.collectedApples}/{gsm.totalApples}</b> (+{gsm.BaseScore:N0} pts)", itemStyle);
            GUILayout.Label($"🔥 Bônus de Sequência (Combos):  <b>+{gsm.totalComboBonusScore:N0} pts</b>", itemStyle);

            if (isVictory)
            {
                GUILayout.Label($"⏱️ Bônus de Tempo Restante ({minutesLeft:D2}:{secondsLeft:D2}):  <b>+{gsm.TimeBonusScore:N0} pts</b>", itemStyle);
            }
            else
            {
                GUILayout.Label($"⏱️ Bônus de Tempo Restante:  <b>0 pts</b> (tempo esgotado)", itemStyle);
            }

            GUILayout.Space(8);

            // Total Grande
            GUIStyle totalStyle = new GUIStyle(GUI.skin.label);
            totalStyle.fontSize = 22;
            totalStyle.fontStyle = FontStyle.Bold;
            totalStyle.alignment = TextAnchor.MiddleCenter;
            totalStyle.normal.textColor = new Color(0.25f, 0.95f, 0.60f);
            GUILayout.Label($"★ PONTUAÇÃO TOTAL: {gsm.CurrentTotalScore:N0} ★", totalStyle);
            GUILayout.Space(8);

            // Posição no Ranking
            if (gsm.lastRecordedRank > 0)
            {
                GUIStyle rankNoticeStyle = new GUIStyle(GUI.skin.label);
                rankNoticeStyle.fontSize = 14;
                rankNoticeStyle.fontStyle = FontStyle.Bold;
                rankNoticeStyle.alignment = TextAnchor.MiddleCenter;
                rankNoticeStyle.normal.textColor = (gsm.lastRecordedRank == 1) ? new Color(1f, 0.85f, 0.1f) : new Color(0.2f, 0.9f, 1f);
                GUILayout.Label($"🎉 {((gsm.lastRecordedRank == 1) ? "NOVO RECORDE!" : "ÓTIMA MARCA!")} #{gsm.lastRecordedRank} no Ranking do Modo {gsm.currentDifficulty}!", rankNoticeStyle);
            }

            GUILayout.Space(6);

            // Exibição dos Top 4 recordes
            DrawMiniLeaderboard(gsm.currentDifficulty);

            GUILayout.FlexibleSpace();

            // Botão Jogar Novamente
            GUI.backgroundColor = new Color(0.18f, 0.85f, 0.45f);
            GUIStyle restartBtn = new GUIStyle(GUI.skin.button);
            restartBtn.fontSize = 17;
            restartBtn.fontStyle = FontStyle.Bold;
            if (GUILayout.Button("🔄 JOGAR NOVAMENTE", restartBtn, GUILayout.Height(42)))
            {
                // Reinicia a partida em memória sem recarregar a cena (mantém a webcam e o MediaPipe ativos sem travar)
                CollectibleApple.ResetAllCollectibles();
                if (flightController != null)
                {
                    flightController.ResetToSpawn();
                }
                gsm.RestartGame();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(6);
            DrawCreditsFooter();

            GUILayout.EndArea();
        }
    }
}
