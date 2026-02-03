using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Game2048API
{
    public class JsonDatabase
    {
        private string dbPath;
        private DatabaseData data;
        private readonly object lockObj = new object();

        public JsonDatabase()
        {
            dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "game2048_data.json");
            LoadDatabase();
        }

        private void LoadDatabase()
        {
            try
            {
                if (File.Exists(dbPath))
                {
                    string json = File.ReadAllText(dbPath);
                    data = JsonSerializer.Deserialize<DatabaseData>(json);
                    Console.WriteLine($" Base de données chargée: {data.Players.Count} joueurs, {data.Games.Count} parties");
                }
                else
                {
                    data = new DatabaseData();
                    SaveDatabase();
                    Console.WriteLine($" Nouvelle base de données créée: {dbPath}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($" Erreur de chargement BDD: {ex.Message}");
                data = new DatabaseData();
            }
        }

        private void SaveDatabase()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(data, options);
                File.WriteAllText(dbPath, json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($" Erreur de sauvegarde: {ex.Message}");
            }
        }

        public bool RegisterPlayer(string playerId, string name, string email = null)
        {
            lock (lockObj)
            {
                try
                {
                    var existingPlayer = data.Players.FirstOrDefault(p => p.PlayerId == playerId);
                    if (existingPlayer != null)
                    {
                        existingPlayer.LastLogin = DateTime.Now;
                        SaveDatabase();
                        return true;
                    }

                    var newPlayer = new PlayerData
                    {
                        PlayerId = playerId,
                        Name = name,
                        Email = email,
                        CreatedAt = DateTime.Now,
                        LastLogin = DateTime.Now
                    };

                    data.Players.Add(newPlayer);

                    var leaderboardEntry = new LeaderboardData
                    {
                        PlayerId = playerId,
                        Name = name,
                        HighScore = 0,
                        BestTile = 0,
                        TotalGames = 0,
                        TotalWins = 0,
                        UpdatedAt = DateTime.Now
                    };

                    data.Leaderboard.Add(leaderboardEntry);
                    SaveDatabase();

                    Console.WriteLine($" Joueur enregistré: {name} ({playerId})");
                    return true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($" Erreur d'enregistrement: {ex.Message}");
                    return false;
                }
            }
        }

        public bool SaveGame(string playerId, int score, int bestTile, int moves, int duration, bool isWin)
        {
            lock (lockObj)
            {
                try
                {
                    var game = new GameData
                    {
                        PlayerId = playerId,
                        Score = score,
                        BestTile = bestTile,
                        MovesCount = moves,
                        Duration = duration,
                        GameDate = DateTime.Now,
                        IsWin = isWin
                    };

                    data.Games.Add(game);

                    var leaderboard = data.Leaderboard.FirstOrDefault(l => l.PlayerId == playerId);
                    if (leaderboard != null)
                    {
                        leaderboard.HighScore = Math.Max(leaderboard.HighScore, score);
                        leaderboard.BestTile = Math.Max(leaderboard.BestTile, bestTile);
                        leaderboard.TotalGames++;
                        if (isWin) leaderboard.TotalWins++;
                        leaderboard.UpdatedAt = DateTime.Now;
                    }

                    SaveDatabase();
                    Console.WriteLine($" Partie sauvegardée: {playerId} - Score: {score}");
                    return true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($" Erreur de sauvegarde partie: {ex.Message}");
                    return false;
                }
            }
        }

        public List<LeaderboardData> GetLeaderboard(int limit = 10)
        {
            lock (lockObj)
            {
                return data.Leaderboard
                    .OrderByDescending(l => l.HighScore)
                    .ThenByDescending(l => l.BestTile)
                    .Take(limit)
                    .ToList();
            }
        }

        public PlayerStatsData GetPlayerStats(string playerId)
        {
            lock (lockObj)
            {
                var leaderboard = data.Leaderboard.FirstOrDefault(l => l.PlayerId == playerId);
                if (leaderboard == null) return null;

                var playerGames = data.Games.Where(g => g.PlayerId == playerId).ToList();
                double avgScore = playerGames.Any() ? playerGames.Average(g => g.Score) : 0;
                int maxScore = playerGames.Any() ? playerGames.Max(g => g.Score) : 0;

                return new PlayerStatsData
                {
                    Name = leaderboard.Name,
                    HighScore = leaderboard.HighScore,
                    BestTile = leaderboard.BestTile,
                    TotalGames = leaderboard.TotalGames,
                    TotalWins = leaderboard.TotalWins,
                    AverageScore = (int)avgScore,
                    MaxScore = maxScore
                };
            }
        }

        public List<GameData> GetPlayerHistory(string playerId, int limit = 10)
        {
            lock (lockObj)
            {
                return data.Games
                    .Where(g => g.PlayerId == playerId)
                    .OrderByDescending(g => g.GameDate)
                    .Take(limit)
                    .ToList();
            }
        }
    }

    // Classes de données
    public class DatabaseData
    {
        public List<PlayerData> Players { get; set; } = new List<PlayerData>();
        public List<GameData> Games { get; set; } = new List<GameData>();
        public List<LeaderboardData> Leaderboard { get; set; } = new List<LeaderboardData>();
    }

    public class PlayerData
    {
        public string PlayerId { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastLogin { get; set; }
    }

    public class GameData
    {
        public string PlayerId { get; set; }
        public int Score { get; set; }
        public int BestTile { get; set; }
        public int MovesCount { get; set; }
        public int Duration { get; set; }
        public DateTime GameDate { get; set; }
        public bool IsWin { get; set; }
    }

    public class LeaderboardData
    {
        public string PlayerId { get; set; }
        public string Name { get; set; }
        public int HighScore { get; set; }
        public int BestTile { get; set; }
        public int TotalGames { get; set; }
        public int TotalWins { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class PlayerStatsData
    {
        public string Name { get; set; }
        public int HighScore { get; set; }
        public int BestTile { get; set; }
        public int TotalGames { get; set; }
        public int TotalWins { get; set; }
        public int AverageScore { get; set; }
        public int MaxScore { get; set; }
    }
}