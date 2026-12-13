using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BirdSimulator.Gameplay
{
    public enum GameDifficulty
    {
        Facil,
        Medio,
        Dificil
    }

    [Serializable]
    public struct ScoreEntry
    {
        public string playerName;
        public int totalScore;
        public int fruitsCollected;
        public int maxFruits;
        public float remainingTime;
        public string date;

        public ScoreEntry(string playerName, int totalScore, int fruitsCollected, int maxFruits, float remainingTime)
        {
            this.playerName = string.IsNullOrWhiteSpace(playerName) ? "Piloto Anônimo" : playerName.Trim();
            this.totalScore = totalScore;
            this.fruitsCollected = fruitsCollected;
            this.maxFruits = maxFruits;
            this.remainingTime = Mathf.Max(0f, remainingTime);
            this.date = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        }
    }

    [Serializable]
    public class DifficultyLeaderboard
    {
        public List<ScoreEntry> entries = new List<ScoreEntry>();
    }

    [Serializable]
    public class LeaderboardSaveData
    {
        public DifficultyLeaderboard facil = new DifficultyLeaderboard();
        public DifficultyLeaderboard medio = new DifficultyLeaderboard();
        public DifficultyLeaderboard dificil = new DifficultyLeaderboard();
    }

    /// <summary>
    /// Gerenciador de Leaderboard persistente por nível de dificuldade.
    /// Armazena os dados em JSON permanente (Application.persistentDataPath/sky_peck_leaderboard.json).
    /// Garante que recordes do modo Fácil, Médio e Difícil fiquem completamente separados.
    /// </summary>
    public class LeaderboardManager
    {
        private static LeaderboardManager _instance;
        public static LeaderboardManager Instance => _instance ?? (_instance = new LeaderboardManager());

        private LeaderboardSaveData _data;
        private readonly string _saveFilePath;

        public LeaderboardManager()
        {
            _saveFilePath = Path.Combine(Application.persistentDataPath, "sky_peck_leaderboard.json");
            LoadData();
        }

        private void LoadData()
        {
            try
            {
                if (File.Exists(_saveFilePath))
                {
                    string json = File.ReadAllText(_saveFilePath);
                    _data = JsonUtility.FromJson<LeaderboardSaveData>(json);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LeaderboardManager] Não foi possível ler leaderboard existente: {ex.Message}");
            }

            if (_data == null)
            {
                _data = new LeaderboardSaveData();
            }

            if (_data.facil == null) _data.facil = new DifficultyLeaderboard();
            if (_data.medio == null) _data.medio = new DifficultyLeaderboard();
            if (_data.dificil == null) _data.dificil = new DifficultyLeaderboard();
        }

        public void SaveData()
        {
            try
            {
                string json = JsonUtility.ToJson(_data, true);
                File.WriteAllText(_saveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LeaderboardManager] Falha ao salvar leaderboard: {ex.Message}");
            }
        }

        public DifficultyLeaderboard GetDifficultyBoard(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Facil: return _data.facil;
                case GameDifficulty.Medio: return _data.medio;
                case GameDifficulty.Dificil: return _data.dificil;
                default: return _data.facil;
            }
        }

        /// <summary>
        /// Adiciona uma nova pontuação ao ranking da dificuldade e salva em disco.
        /// Retorna a posição conquistada (1 = 1º lugar), ou -1 se não ranqueado.
        /// </summary>
        public int AddScore(GameDifficulty difficulty, ScoreEntry newEntry)
        {
            DifficultyLeaderboard board = GetDifficultyBoard(difficulty);
            board.entries.Add(newEntry);

            // Ordena decrescente por pontuação total; em caso de empate, pelo tempo restante
            board.entries.Sort((a, b) =>
            {
                int scoreCompare = b.totalScore.CompareTo(a.totalScore);
                if (scoreCompare != 0) return scoreCompare;
                return b.remainingTime.CompareTo(a.remainingTime);
            });

            // Mantém os 10 melhores
            if (board.entries.Count > 10)
            {
                board.entries.RemoveRange(10, board.entries.Count - 10);
            }

            SaveData();

            // Localiza a posição do novo registro
            int rank = board.entries.FindIndex(e =>
                e.playerName == newEntry.playerName &&
                e.totalScore == newEntry.totalScore &&
                Mathf.Abs(e.remainingTime - newEntry.remainingTime) < 0.05f) + 1;

            return rank > 0 ? rank : board.entries.Count;
        }

        public List<ScoreEntry> GetTopScores(GameDifficulty difficulty, int count = 5)
        {
            DifficultyLeaderboard board = GetDifficultyBoard(difficulty);
            int take = Mathf.Min(count, board.entries.Count);
            return board.entries.GetRange(0, take);
        }

        public void ClearDifficulty(GameDifficulty difficulty)
        {
            GetDifficultyBoard(difficulty).entries.Clear();
            SaveData();
        }
    }
}
