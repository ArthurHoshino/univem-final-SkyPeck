using System;
using UnityEngine;

namespace BirdSimulator.Gameplay
{
    public enum GameState
    {
        PreGame_Setup,
        InFlight,
        GameOver_Victory,
        GameOver_Timeout
    }

    /// <summary>
    /// Gerenciador central de pontuação, combos, dificuldades e estado de jogo.
    /// Suporta:
    /// - Separação por níveis de dificuldade com limites de tempo reais (Fácil 5min, Médio 3.5min, Difícil 2min);
    /// - Sistema de combo/streak com janela temporal renovável a cada fruta coletada;
    /// - Cálculo de pontuação final discriminado: Frutas + Bônus de Combo + Bônus de Tempo Restante;
    /// - Integração com Leaderboard persistente por dificuldade.
    /// </summary>
    public class GameScoreManager : MonoBehaviour
    {
        public static GameScoreManager Instance { get; private set; }

        [Header("Estado Geral")]
        public GameState CurrentState { get; private set; } = GameState.PreGame_Setup;
        public GameDifficulty currentDifficulty = GameDifficulty.Facil;
        public string currentPlayerName = "Piloto 1";

        [Header("Frutas")]
        public int totalApples = 16;
        public int collectedApples { get; private set; } = 0;

        [Header("Tempo e Dificuldade")]
        [Tooltip("Duração máxima em segundos por nível de dificuldade.")]
        public float timeLimit { get; private set; } = 300f; // Padrão: Fácil (5 minutos)
        public float remainingTime { get; private set; } = 300f;
        public float elapsedTime { get; private set; } = 0f;

        [Header("Sistema de Combo / Sequência")]
        [Tooltip("Janela de tempo em segundos para alcançar a próxima fruta antes de perder a sequência.")]
        public float comboWindowDuration = 12.0f;
        public int currentCombo { get; private set; } = 0;
        public float comboTimer { get; private set; } = 0f;
        public int totalComboBonusScore { get; private set; } = 0;
        public int lastComboBonusAdded { get; private set; } = 0;

        // Leaderboard
        public int lastRecordedRank { get; private set; } = -1;

        // Cálculos de Pontuação
        public int BaseScore => collectedApples * 500;
        public int TimeBonusScore => (CurrentState == GameState.GameOver_Victory && remainingTime > 0f)
            ? Mathf.FloorToInt(remainingTime) * 25
            : 0;
        public int CurrentTotalScore => BaseScore + totalComboBonusScore + (CurrentState == GameState.GameOver_Victory ? TimeBonusScore : 0);

        public bool IsComboActive => comboTimer > 0f && currentCombo > 1;

        // Eventos opcionais
        public event Action<int, int> OnFruitCollected;
        public event Action<int, int> OnComboUpdated; // currentCombo, addedBonus
        public event Action<GameState> OnGameStateChanged;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            // Recupera último nome utilizado do PlayerPrefs
            currentPlayerName = PlayerPrefs.GetString("SkyPeck_LastPlayerName", "Piloto 1");
            int savedDiff = PlayerPrefs.GetInt("SkyPeck_LastDifficulty", 0);
            currentDifficulty = (GameDifficulty)Mathf.Clamp(savedDiff, 0, 2);

            ConfigureDifficulty(currentDifficulty);
        }

        private void Update()
        {
            if (CurrentState == GameState.InFlight)
            {
                elapsedTime += Time.deltaTime;
                remainingTime -= Time.deltaTime;

                // Atualização da contagem regressiva do combo ativo
                if (comboTimer > 0f)
                {
                    comboTimer -= Time.deltaTime;
                    if (comboTimer <= 0f)
                    {
                        // Combo expirou
                        currentCombo = 0;
                        comboTimer = 0f;
                    }
                }

                // Verificação de tempo esgotado
                if (remainingTime <= 0f)
                {
                    remainingTime = 0f;
                    EndFlight(victory: false);
                }
            }
        }

        public void ConfigureDifficulty(GameDifficulty diff)
        {
            currentDifficulty = diff;
            switch (diff)
            {
                case GameDifficulty.Facil:
                    timeLimit = 300f; // 5 minutos
                    break;
                case GameDifficulty.Medio:
                    timeLimit = 210f; // 3.5 minutos
                    break;
                case GameDifficulty.Dificil:
                    timeLimit = 120f; // 2 minutos
                    break;
            }
            remainingTime = timeLimit;
        }

        /// <summary>
        /// Inicia o voo após a seleção de nome e dificuldade na tela inicial.
        /// </summary>
        public void StartFlight(string playerName, GameDifficulty difficulty)
        {
            if (!string.IsNullOrWhiteSpace(playerName))
            {
                currentPlayerName = playerName.Trim();
                PlayerPrefs.SetString("SkyPeck_LastPlayerName", currentPlayerName);
            }

            ConfigureDifficulty(difficulty);
            PlayerPrefs.SetInt("SkyPeck_LastDifficulty", (int)difficulty);
            PlayerPrefs.Save();

            collectedApples = 0;
            elapsedTime = 0f;
            currentCombo = 0;
            comboTimer = 0f;
            totalComboBonusScore = 0;
            lastComboBonusAdded = 0;
            lastRecordedRank = -1;

            CurrentState = GameState.InFlight;
            OnGameStateChanged?.Invoke(CurrentState);

            Debug.Log($"[GameScoreManager] Voo iniciado! Piloto: {currentPlayerName} | Dificuldade: {currentDifficulty} | Tempo: {timeLimit}s");
        }

        /// <summary>
        /// Registra a coleta de um alimento com cálculo dinâmico de combo.
        /// </summary>
        public void CollectFruit(string fruitName = "Fruta")
        {
            if (CurrentState != GameState.InFlight) return;

            collectedApples++;

            // Lógica de sequência / Combo
            if (comboTimer > 0f)
            {
                // Coletou antes da janela expirar: incrementa combo!
                currentCombo++;
            }
            else
            {
                // Primeira fruta ou combo anterior já havia expirado
                currentCombo = 1;
            }

            // Renova o tempo da janela do combo para os 12 segundos completos
            comboTimer = comboWindowDuration;

            // Bônus adicional por sequência (+150 pontos por nível de combo a partir do x2)
            if (currentCombo > 1)
            {
                lastComboBonusAdded = (currentCombo - 1) * 150;
                totalComboBonusScore += lastComboBonusAdded;
            }
            else
            {
                lastComboBonusAdded = 0;
            }

            OnFruitCollected?.Invoke(collectedApples, totalApples);
            OnComboUpdated?.Invoke(currentCombo, lastComboBonusAdded);

            Debug.Log($"[SkyPeck] {fruitName} coletada! ({collectedApples}/{totalApples}) | Combo x{currentCombo} (+{lastComboBonusAdded} pts)");

            // Checagem de vitória
            if (collectedApples >= totalApples)
            {
                EndFlight(victory: true);
            }
        }

        public void CollectApple()
        {
            CollectFruit("Maçã");
        }

        /// <summary>
        /// Finaliza a partida (por vitória ou tempo esgotado), calcula o placar final e grava no Leaderboard.
        /// </summary>
        public void EndFlight(bool victory)
        {
            if (CurrentState == GameState.GameOver_Victory || CurrentState == GameState.GameOver_Timeout) return;

            CurrentState = victory ? GameState.GameOver_Victory : GameState.GameOver_Timeout;

            // Salva no Leaderboard da respectiva dificuldade
            ScoreEntry entry = new ScoreEntry(
                currentPlayerName,
                CurrentTotalScore,
                collectedApples,
                totalApples,
                remainingTime
            );

            lastRecordedRank = LeaderboardManager.Instance.AddScore(currentDifficulty, entry);
            OnGameStateChanged?.Invoke(CurrentState);

            Debug.Log($"[GameScoreManager] Fim de voo! Vitória: {victory} | Pontuação Final: {CurrentTotalScore} | Rank na dificuldade {currentDifficulty}: #{lastRecordedRank}");
        }

        /// <summary>
        /// Retorna o multiplicador de frequência sonora do sino (aumenta o tom conforme o combo sobe).
        /// </summary>
        public float GetComboPitchMultiplier()
        {
            if (currentCombo <= 1) return 1.0f;
            return 1.0f + Mathf.Min((currentCombo - 1) * 0.08f, 0.70f);
        }

        public void RestartGame()
        {
            CurrentState = GameState.PreGame_Setup;
            collectedApples = 0;
            elapsedTime = 0f;
            currentCombo = 0;
            comboTimer = 0f;
            totalComboBonusScore = 0;
            lastComboBonusAdded = 0;
            lastRecordedRank = -1;
            ConfigureDifficulty(currentDifficulty);
            OnGameStateChanged?.Invoke(CurrentState);
        }
    }
}
