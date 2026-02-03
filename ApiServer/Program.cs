using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Game2048API
{
    public class Player
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int Score { get; set; }
        public int BestTile { get; set; }
        public DateTime LastUpdate { get; set; }
        public bool IsPlaying { get; set; }
        public int MovesCount { get; set; }
        public DateTime StartTime { get; set; }
    }

    public class Leaderboard
    {
        public List<Player> Players { get; set; } = new List<Player>();
        public DateTime LastUpdate { get; set; }
    }

    class Program
    {
        private static Leaderboard leaderboard = new Leaderboard();
        private static HttpListener listener;
        private static readonly object lockObj = new object();
        private static JsonDatabase database;

        static async Task Main(string[] args)
        {
            Console.WriteLine("=== API REST 2048 - Serveur de Classement ===");
            Console.WriteLine("Démarrage sur http://localhost:8080/");
            
            database = new JsonDatabase();
            
            listener = new HttpListener();
            listener.Prefixes.Add("http://localhost:8080/");
            
            try
            {
                listener.Start();
                Console.WriteLine("✅ API démarrée avec succès!\n");
                Console.WriteLine("Endpoints disponibles:");
                Console.WriteLine("  GET  /leaderboard - Classement temps réel");
                Console.WriteLine("  GET  /leaderboard/database - Classement permanent");
                Console.WriteLine("  POST /player/register - Inscription");
                Console.WriteLine("  POST /player/update - Mise à jour score");
                Console.WriteLine("  POST /player/savegame - Sauvegarder partie");
                Console.WriteLine("  GET  /player/{id}/stats - Statistiques");
                Console.WriteLine("  GET  /player/{id}/history - Historique\n");

                while (true)
                {
                    var context = await listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequest(context));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Erreur: {ex.Message}");
            }
        }

        static async Task HandleRequest(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            response.AddHeader("Access-Control-Allow-Origin", "*");
            response.AddHeader("Access-Control-Allow-Methods", "GET, POST, DELETE");
            response.AddHeader("Access-Control-Allow-Headers", "Content-Type");

            try
            {
                string path = request.Url.AbsolutePath;
                string method = request.HttpMethod;

                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {method} {path}");

                string responseString = "";

                if (method == "OPTIONS")
                {
                    response.StatusCode = 200;
                    response.Close();
                    return;
                }

                if (path == "/leaderboard" && method == "GET")
                {
                    responseString = GetLeaderboard();
                }
                else if (path == "/leaderboard/database" && method == "GET")
                {
                    responseString = GetLeaderboardFromDatabase();
                }
                else if (path == "/player/register" && method == "POST")
                {
                    responseString = await RegisterPlayer(request);
                }
                else if (path == "/player/update" && method == "POST")
                {
                    responseString = await UpdatePlayer(request);
                }
                else if (path == "/player/savegame" && method == "POST")
                {
                    responseString = await SaveGame(request);
                }
                else if (path.StartsWith("/player/") && path.EndsWith("/stats") && method == "GET")
                {
                    string id = path.Replace("/player/", "").Replace("/stats", "");
                    responseString = GetPlayerStats(id);
                }
                else if (path.StartsWith("/player/") && path.EndsWith("/history") && method == "GET")
                {
                    string id = path.Replace("/player/", "").Replace("/history", "");
                    responseString = GetPlayerHistory(id);
                }
                else if (path.StartsWith("/player/") && method == "DELETE")
                {
                    string id = path.Replace("/player/", "");
                    responseString = DisconnectPlayer(id);
                }
                else
                {
                    response.StatusCode = 404;
                    responseString = JsonSerializer.Serialize(new { error = "Endpoint non trouvé" });
                }

                byte[] buffer = Encoding.UTF8.GetBytes(responseString);
                response.ContentType = "application/json";
                response.ContentLength64 = buffer.Length;
                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                response.Close();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Erreur: {ex.Message}");
                response.StatusCode = 500;
                response.Close();
            }
        }

        static string GetLeaderboard()
        {
            lock (lockObj)
            {
                leaderboard.Players.RemoveAll(p => 
                    (DateTime.Now - p.LastUpdate).TotalMinutes > 2);

                var sortedPlayers = leaderboard.Players
                    .OrderByDescending(p => p.Score)
                    .ThenByDescending(p => p.BestTile)
                    .Select((p, index) => new
                    {
                        rank = index + 1,
                        name = p.Name,
                        score = p.Score,
                        bestTile = p.BestTile,
                        isPlaying = p.IsPlaying,
                        moves = p.MovesCount
                    })
                    .ToList();

                leaderboard.LastUpdate = DateTime.Now;

                var result = new
                {
                    totalPlayers = sortedPlayers.Count,
                    activePlayers = sortedPlayers.Count(p => p.isPlaying),
                    lastUpdate = leaderboard.LastUpdate,
                    rankings = sortedPlayers
                };

                return JsonSerializer.Serialize(result);
            }
        }

        static string GetLeaderboardFromDatabase()
        {
            var dbLeaderboard = database.GetLeaderboard(20);
            
            var result = new
            {
                totalPlayers = dbLeaderboard.Count,
                rankings = dbLeaderboard.Select((p, index) => new
                {
                    rank = index + 1,
                    name = p.Name,
                    highScore = p.HighScore,
                    bestTile = p.BestTile,
                    totalGames = p.TotalGames,
                    totalWins = p.TotalWins,
                    winRate = p.TotalGames > 0 ? Math.Round((double)p.TotalWins / p.TotalGames * 100, 1) : 0
                }).ToList()
            };

            return JsonSerializer.Serialize(result);
        }

        static async Task<string> RegisterPlayer(HttpListenerRequest request)
        {
            using var reader = new System.IO.StreamReader(request.InputStream, request.ContentEncoding);
            string body = await reader.ReadToEndAsync();
            
            var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body);
            
            if (!data.ContainsKey("name"))
            {
                return JsonSerializer.Serialize(new { error = "Nom requis" });
            }

            lock (lockObj)
            {
                string playerId = Guid.NewGuid().ToString().Substring(0, 8);
                string name = data["name"].GetString();
                string email = data.ContainsKey("email") && data["email"].ValueKind == JsonValueKind.String 
                    ? data["email"].GetString() : null;

                var player = new Player
                {
                    Id = playerId,
                    Name = name,
                    Score = 0,
                    BestTile = 2,
                    LastUpdate = DateTime.Now,
                    IsPlaying = false,
                    MovesCount = 0,
                    StartTime = DateTime.Now
                };

                leaderboard.Players.Add(player);
                database.RegisterPlayer(playerId, name, email);
                
                Console.WriteLine($"✅ Nouveau joueur: {player.Name} (ID: {playerId})");

                return JsonSerializer.Serialize(new
                {
                    success = true,
                    playerId = playerId,
                    message = $"Bienvenue {player.Name}!"
                });
            }
        }

        static async Task<string> UpdatePlayer(HttpListenerRequest request)
        {
            using var reader = new System.IO.StreamReader(request.InputStream, request.ContentEncoding);
            string body = await reader.ReadToEndAsync();
            
            var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body);
            
            if (!data.ContainsKey("playerId"))
            {
                return JsonSerializer.Serialize(new { error = "ID joueur requis" });
            }

            string playerId = data["playerId"].GetString();

            lock (lockObj)
            {
                var player = leaderboard.Players.FirstOrDefault(p => p.Id == playerId);
                
                if (player == null)
                {
                    return JsonSerializer.Serialize(new { error = "Joueur non trouvé" });
                }

                if (data.ContainsKey("score"))
                    player.Score = data["score"].GetInt32();
                
                if (data.ContainsKey("bestTile"))
                    player.BestTile = data["bestTile"].GetInt32();
                
                if (data.ContainsKey("isPlaying"))
                    player.IsPlaying = data["isPlaying"].GetBoolean();
                
                if (data.ContainsKey("moves"))
                    player.MovesCount = data["moves"].GetInt32();

                player.LastUpdate = DateTime.Now;

                int rank = leaderboard.Players
                    .OrderByDescending(p => p.Score)
                    .ThenByDescending(p => p.BestTile)
                    .ToList()
                    .FindIndex(p => p.Id == playerId) + 1;

                Console.WriteLine($"📊 {player.Name}: Score={player.Score}, Rang={rank}");

                return JsonSerializer.Serialize(new
                {
                    success = true,
                    rank = rank,
                    totalPlayers = leaderboard.Players.Count
                });
            }
        }

        static async Task<string> SaveGame(HttpListenerRequest request)
        {
            using var reader = new System.IO.StreamReader(request.InputStream, request.ContentEncoding);
            string body = await reader.ReadToEndAsync();
            
            var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body);
            
            if (!data.ContainsKey("playerId"))
            {
                return JsonSerializer.Serialize(new { error = "ID joueur requis" });
            }

            string playerId = data["playerId"].GetString();
            int score = data["score"].GetInt32();
            int bestTile = data["bestTile"].GetInt32();
            int moves = data["moves"].GetInt32();
            int duration = data.ContainsKey("duration") ? data["duration"].GetInt32() : 0;
            bool isWin = bestTile >= 2048;

            bool saved = database.SaveGame(playerId, score, bestTile, moves, duration, isWin);

            return JsonSerializer.Serialize(new
            {
                success = saved,
                message = saved ? "Partie sauvegardée" : "Erreur de sauvegarde"
            });
        }

        static string GetPlayerStats(string playerId)
        {
            var stats = database.GetPlayerStats(playerId);
            
            if (stats == null)
            {
                return JsonSerializer.Serialize(new { error = "Joueur non trouvé" });
            }

            return JsonSerializer.Serialize(new
            {
                name = stats.Name,
                highScore = stats.HighScore,
                bestTile = stats.BestTile,
                totalGames = stats.TotalGames,
                totalWins = stats.TotalWins,
                averageScore = stats.AverageScore,
                winRate = stats.TotalGames > 0 ? Math.Round((double)stats.TotalWins / stats.TotalGames * 100, 1) : 0
            });
        }

        static string GetPlayerHistory(string playerId)
        {
            var history = database.GetPlayerHistory(playerId, 10);
            
            return JsonSerializer.Serialize(new
            {
                totalGames = history.Count,
                games = history.Select(g => new
                {
                    score = g.Score,
                    bestTile = g.BestTile,
                    moves = g.MovesCount,
                    duration = g.Duration,
                    date = g.GameDate,
                    isWin = g.IsWin
                }).ToList()
            });
        }

        static string DisconnectPlayer(string playerId)
        {
            lock (lockObj)
            {
                var player = leaderboard.Players.FirstOrDefault(p => p.Id == playerId);
                
                if (player != null)
                {
                    leaderboard.Players.Remove(player);
                    Console.WriteLine($"👋 {player.Name} déconnecté");
                    return JsonSerializer.Serialize(new { success = true, message = "Joueur déconnecté" });
                }

                return JsonSerializer.Serialize(new { error = "Joueur non trouvé" });
            }
        }
    }
}