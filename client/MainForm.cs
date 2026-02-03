using System;
using System.Drawing;
using System.Windows.Forms;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Timer=System.Windows.Forms.Timer;

namespace Game2048Client
{
    // ========== CLASSE GAMESTATE SIMPLIFIÉE ==========
    public class GameState
    {
        public List<List<int>> grid { get; set; }
        public int score { get; set; }
        public bool gameOver { get; set; }
        
        // Méthode helper pour accéder facilement à la grille
        public int GetCell(int row, int col)
        {
            if (grid != null && row >= 0 && row < grid.Count && col >= 0 && col < grid[row].Count)
                return grid[row][col];
            return 0;
        }
    }

    // ========== FORMULAIRE PRINCIPAL ==========
    public class MainForm : Form
    {
        private Panel gamePanel;
        private Panel controlPanel;
        private Label scoreLabel;
        private Label rankLabel;
        private Label playerNameLabel;
        private Label timerLabel;
        private Label[,] tiles;
        private Button startButton;
        private Button resetButton;
        private Button statsButton;
        private ListBox leaderboardListBox;
        private Timer leaderboardTimer;
        private Timer gameTimer;
        
        private UdpClient udpClient;
        private IPEndPoint serverEndPoint;
        private System.Net.Http.HttpClient httpClient;
        
        private string playerId;
        private string playerName;
        private int score;
        private int bestTile;
        private int movesCount;
        private bool gameOver;
        private bool gameStarted;
        private DateTime gameStartTime;
        
        private CancellationTokenSource udpCancellationTokenSource;
        private bool isListeningUDP = false;

        private readonly Color[] tileColors = new Color[]
        {
            Color.FromArgb(205, 193, 180),  // 0
            Color.FromArgb(238, 228, 218),  // 2
            Color.FromArgb(237, 224, 200),  // 4
            Color.FromArgb(242, 177, 121),  // 8
            Color.FromArgb(245, 149, 99),   // 16
            Color.FromArgb(246, 124, 95),   // 32
            Color.FromArgb(246, 94, 59),    // 64
            Color.FromArgb(237, 207, 114),  // 128
            Color.FromArgb(237, 204, 97),   // 256
            Color.FromArgb(237, 200, 80),   // 512
            Color.FromArgb(237, 197, 63),   // 1024
            Color.FromArgb(237, 194, 46)    // 2048
        };

        public MainForm()
        {
            InitializeComponent();
            InitializeNetwork();
            AskPlayerName();
        }

        private void AskPlayerName()
        {
            using (var nameDialog = new Form())
            {
                nameDialog.Text = "Inscription - 2048 Multijoueur";
                nameDialog.Size = new Size(400, 250);
                nameDialog.StartPosition = FormStartPosition.CenterScreen;
                nameDialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                nameDialog.MaximizeBox = false;
                nameDialog.MinimizeBox = false;
                nameDialog.BackColor = Color.FromArgb(250, 248, 239);

                Label titleLabel = new Label
                {
                    Text = "🎮 BIENVENUE AU JEU 2048",
                    Location = new Point(20, 20),
                    Size = new Size(350, 30),
                    Font = new Font("Arial", 14, FontStyle.Bold),
                    ForeColor = Color.FromArgb(119, 110, 101),
                    TextAlign = ContentAlignment.MiddleCenter
                };

                Label nameLabel = new Label
                {
                    Text = "Votre nom :",
                    Location = new Point(20, 65),
                    Size = new Size(100, 20),
                    Font = new Font("Arial", 10, FontStyle.Bold),
                    ForeColor = Color.FromArgb(119, 110, 101)
                };

                TextBox nameBox = new TextBox
                {
                    Location = new Point(20, 90),
                    Size = new Size(340, 30),
                    Font = new Font("Arial", 12)
                };

                Label emailLabel = new Label
                {
                    Text = "Email (optionnel) :",
                    Location = new Point(20, 125),
                    Size = new Size(150, 20),
                    Font = new Font("Arial", 10, FontStyle.Bold),
                    ForeColor = Color.FromArgb(119, 110, 101)
                };

                TextBox emailBox = new TextBox
                {
                    Location = new Point(20, 150),
                    Size = new Size(340, 30),
                    Font = new Font("Arial", 12)
                };

                Button okButton = new Button
                {
                    Text = "S'INSCRIRE ET JOUER",
                    DialogResult = DialogResult.OK,
                    Location = new Point(110, 195),
                    Size = new Size(160, 35),
                    BackColor = Color.FromArgb(143, 122, 102),
                    ForeColor = Color.White,
                    Font = new Font("Arial", 10, FontStyle.Bold),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand
                };
                okButton.FlatAppearance.BorderSize = 0;

                nameDialog.Controls.AddRange(new Control[] { 
                    titleLabel, nameLabel, nameBox, emailLabel, emailBox, okButton 
                });
                nameDialog.AcceptButton = okButton;

                if (nameDialog.ShowDialog() == DialogResult.OK)
                {
                    playerName = string.IsNullOrWhiteSpace(nameBox.Text) ? 
                        "Joueur" + new Random().Next(1000, 9999) : nameBox.Text.Trim();
                    
                    string email = emailBox.Text.Trim();
                    RegisterPlayer(email);
                }
                else
                {
                    Application.Exit();
                }
            }
        }

        private void InitializeComponent()
        {
            this.Text = "2048 Multijoueur - Compétition en temps réel";
            this.Size = new Size(750, 700);
            this.BackColor = Color.FromArgb(250, 248, 239);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            
            // S'assurer que le formulaire peut recevoir le focus
            this.Load += (s, e) => this.Focus();

            controlPanel = new Panel
            {
                Location = new Point(20, 20),
                Size = new Size(450, 140),
                BackColor = Color.FromArgb(187, 173, 160)
            };

            Label titleLabel = new Label
            {
                Text = "2048",
                Font = new Font("Arial", 48, FontStyle.Bold),
                ForeColor = Color.FromArgb(119, 110, 101),
                Location = new Point(10, 10),
                Size = new Size(150, 60),
                AutoSize = false
            };

            playerNameLabel = new Label
            {
                Text = "Joueur: ...",
                Font = new Font("Arial", 11, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(10, 75),
                Size = new Size(250, 20),
                AutoSize = false
            };

            timerLabel = new Label
            {
                Text = " Temps: 00:00",
                Font = new Font("Arial", 11, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(10, 100),
                Size = new Size(200, 20),
                AutoSize = false
            };

            scoreLabel = new Label
            {
                Text = "Score: 0",
                Font = new Font("Arial", 13, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(143, 122, 102),
                Location = new Point(175, 15),
                Size = new Size(125, 30),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false
            };

            rankLabel = new Label
            {
                Text = "Rang: -",
                Font = new Font("Arial", 13, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(143, 122, 102),
                Location = new Point(315, 15),
                Size = new Size(125, 30),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false
            };

            startButton = new Button
            {
                Text = "▶ COMMENCER",
                Location = new Point(175, 55),
                Size = new Size(125, 35),
                BackColor = Color.FromArgb(46, 204, 113),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Arial", 10, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabStop = false  // Empêche le bouton de prendre le focus
            };
            startButton.FlatAppearance.BorderSize = 0;
            startButton.Click += StartButton_Click;

            resetButton = new Button
            {
                Text = "↻ NOUVEAU",
                Location = new Point(315, 55),
                Size = new Size(125, 35),
                BackColor = Color.FromArgb(231, 76, 60),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Arial", 10, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand,
                TabStop = false  // Empêche le bouton de prendre le focus
            };
            resetButton.FlatAppearance.BorderSize = 0;
            resetButton.Click += ResetButton_Click;

            statsButton = new Button
            {
                Text = " STATS",
                Location = new Point(175, 100),
                Size = new Size(125, 30),
                BackColor = Color.FromArgb(52, 152, 219),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Arial", 9, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabStop = false  // Empêche le bouton de prendre le focus
            };
            statsButton.FlatAppearance.BorderSize = 0;
            statsButton.Click += StatsButton_Click;

            controlPanel.Controls.AddRange(new Control[] { 
                titleLabel, playerNameLabel, timerLabel, scoreLabel, rankLabel, 
                startButton, resetButton, statsButton 
            });

            gamePanel = new Panel
            {
                Location = new Point(20, 170),
                Size = new Size(450, 450),
                BackColor = Color.FromArgb(187, 173, 160)
            };

            tiles = new Label[4, 4];
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    tiles[i, j] = new Label
                    {
                        Size = new Size(100, 100),
                        Location = new Point(10 + j * 110, 10 + i * 110),
                        BackColor = tileColors[0],
                        Font = new Font("Arial", 32, FontStyle.Bold),
                        ForeColor = Color.FromArgb(119, 110, 101),
                        TextAlign = ContentAlignment.MiddleCenter,
                        Text = "",
                        AutoSize = false
                    };
                    gamePanel.Controls.Add(tiles[i, j]);
                }
            }

            Label instructionsLabel = new Label
            {
                Text = "Cliquez sur COMMENCER pour démarrer la partie\nUtilisez les flèches du clavier pour jouer",
                Location = new Point(20, 630),
                Size = new Size(450, 40),
                Font = new Font("Arial", 9, FontStyle.Italic),
                ForeColor = Color.FromArgb(119, 110, 101),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false
            };

            Label leaderboardTitle = new Label
            {
                Text = " CLASSEMENT TEMPS RÉEL",
                Location = new Point(490, 20),
                Size = new Size(240, 30),
                Font = new Font("Arial", 11, FontStyle.Bold),
                ForeColor = Color.FromArgb(119, 110, 101),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(187, 173, 160),
                AutoSize = false
            };

            leaderboardListBox = new ListBox
            {
                Location = new Point(490, 55),
                Size = new Size(240, 565),
                Font = new Font("Consolas", 9),
                BackColor = Color.FromArgb(250, 248, 239),
                BorderStyle = BorderStyle.FixedSingle,
                SelectionMode = SelectionMode.None
            };

            this.Controls.AddRange(new Control[] { 
                controlPanel, gamePanel, instructionsLabel, leaderboardTitle, leaderboardListBox 
            });

            leaderboardTimer = new Timer();
            leaderboardTimer.Interval = 2000;
            leaderboardTimer.Tick += async (s, e) => await UpdateLeaderboard();
            leaderboardTimer.Start();

            gameTimer = new Timer();
            gameTimer.Interval = 1000;
            gameTimer.Tick += GameTimer_Tick;
        }

        private void InitializeNetwork()
        {
            try
            {
                udpClient = new UdpClient(0);
                serverEndPoint = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 5000);
                httpClient = new System.Net.Http.HttpClient
                {
                    Timeout = TimeSpan.FromSeconds(10)
                };
                
                StartUDPListener();
                
                Console.WriteLine("Réseau initialisé");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur réseau: {ex.Message}", "Erreur", 
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void StartUDPListener()
        {
            udpCancellationTokenSource = new CancellationTokenSource();
            isListeningUDP = true;

            await Task.Run(async () =>
            {
                while (isListeningUDP && !udpCancellationTokenSource.Token.IsCancellationRequested)
                {
                    try
                    {
                        var result = await udpClient.ReceiveAsync();
                        string responseStr = Encoding.UTF8.GetString(result.Buffer);
                        
                        Console.WriteLine($" UDP Reçu: {responseStr.Substring(0, Math.Min(50, responseStr.Length))}...");
                        
                        this.Invoke(new Action(() => ProcessResponse(responseStr)));
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($" Erreur réception UDP: {ex.Message}");
                    }
                }
            }, udpCancellationTokenSource.Token);
        }

        private async void RegisterPlayer(string email = null)
        {
            try
            {
                var data = new Dictionary<string, string> { { "name", playerName } };
                if (!string.IsNullOrWhiteSpace(email))
                    data.Add("email", email);

                var json = JsonSerializer.Serialize(data);
                var content = new System.Net.Http.StringContent(json, Encoding.UTF8, "application/json");

                var response = await httpClient.PostAsync("http://localhost:8080/player/register", content);
                response.EnsureSuccessStatusCode();
                
                var responseString = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(responseString);

                if (result.TryGetProperty("playerId", out var idElement))
                {
                    playerId = idElement.GetString();
                    playerNameLabel.Text = $"👤 {playerName}";
                    Console.WriteLine($" Enregistré avec l'ID: {playerId}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Connexion API échouée: {ex.Message}\nMode solo activé.", 
                    "Avertissement", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                playerId = Guid.NewGuid().ToString();
            }
        }

        private void StartButton_Click(object sender, EventArgs e)
        {
            if (!gameStarted)
            {
                StartNewGame();
                startButton.Enabled = false;
                resetButton.Enabled = true;
                gameStarted = true;
                gameStartTime = DateTime.Now;
                gameTimer.Start();
                
                UpdateAPIScore(true);
                
                // Remettre le focus sur le formulaire après le clic
                this.Focus();
            }
        }

        private void ResetButton_Click(object sender, EventArgs e)
        {
            if (gameStarted && !gameOver)
            {
                var result = MessageBox.Show(
                    "Voulez-vous vraiment recommencer ?\nLa partie actuelle sera sauvegardée.",
                    "Nouvelle partie",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );

                if (result == DialogResult.Yes)
                {
                    SaveCurrentGame();
                    StartNewGame();
                    this.Focus();  // Remettre le focus
                }
            }
            else if (gameOver)
            {
                StartNewGame();
                this.Focus();  // Remettre le focus
            }
        }

        private async void StatsButton_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(playerId)) return;

            try
            {
                var response = await httpClient.GetStringAsync($"http://localhost:8080/player/{playerId}/stats");
                var stats = JsonSerializer.Deserialize<JsonElement>(response);

                string message = $" STATISTIQUES DE {playerName}\n\n";
                message += $" Meilleur score: {stats.GetProperty("highScore").GetInt32()}\n";
                message += $" Meilleure tuile: {stats.GetProperty("bestTile").GetInt32()}\n";
                message += $" Parties jouées: {stats.GetProperty("totalGames").GetInt32()}\n";
                message += $" Victoires: {stats.GetProperty("totalWins").GetInt32()}\n";
                message += $" Score moyen: {stats.GetProperty("averageScore").GetInt32()}\n";
                message += $" Taux de victoire: {stats.GetProperty("winRate").GetDouble():F2}%";

                MessageBox.Show(message, "Vos statistiques", MessageBoxButtons.OK, MessageBoxIcon.Information);
                
                this.Focus();  // Remettre le focus après fermeture de la boîte de dialogue
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Impossible de récupérer les stats: {ex.Message}", "Erreur", 
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.Focus();
            }
        }

        private void GameTimer_Tick(object sender, EventArgs e)
        {
            if (gameStarted && !gameOver)
            {
                TimeSpan elapsed = DateTime.Now - gameStartTime;
                timerLabel.Text = $" {elapsed:mm\\:ss}";
            }
        }

        private void StartNewGame()
        {
            movesCount = 0;
            score = 0;
            bestTile = 0;
            gameOver = false;
            gameStarted = true;
            gameStartTime = DateTime.Now;
            
            scoreLabel.Text = "Score: 0";
            timerLabel.Text = " 00:00";
            
            Console.WriteLine("🎮 Démarrage nouvelle partie...");
            Console.WriteLine($"   - GameStarted: {gameStarted}");
            Console.WriteLine($"   - GameOver: {gameOver}");
            Console.WriteLine($"   - Envoi commande NEW au serveur UDP");
            
            SendCommand("NEW");
        }

        private void SendCommand(string command)
        {
            try
            {
                Console.WriteLine($" Envoi: {command}");
                byte[] data = Encoding.UTF8.GetBytes(command);
                udpClient.Send(data, data.Length, serverEndPoint);
            }
            catch (Exception ex)
            {
                Console.WriteLine($" Erreur envoi UDP: {ex.Message}");
                MessageBox.Show($"Erreur de connexion au serveur UDP.\n\n{ex.Message}", 
                    "Erreur Réseau", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ProcessResponse(string response)
        {
            try
            {
                Console.WriteLine($" Traitement réponse...");
                string[] parts = response.Split(new[] { '|' }, 2);
                
                if (parts[0] == "OK" && parts.Length > 1)
                {
                    var gameState = JsonSerializer.Deserialize<GameState>(parts[1]);
                    
                    if (gameState != null)
                    {
                        Console.WriteLine($" État reçu - Score: {gameState.score}, GameOver: {gameState.gameOver}");
                        Console.WriteLine($"   Grille: {gameState.grid?.Count ?? 0} lignes");
                        UpdateUI(gameState);
                        UpdateAPIScore();
                    }
                    else
                    {
                        Console.WriteLine(" GameState null après désérialisation");
                    }
                }
                else if (parts[0] == "ERROR")
                {
                    Console.WriteLine($" Erreur serveur: {(parts.Length > 1 ? parts[1] : "Inconnue")}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($" Erreur traitement réponse: {ex.Message}");
                Console.WriteLine($"   StackTrace: {ex.StackTrace}");
            }
        }

        private void UpdateUI(GameState state)
        {
            if (state == null || state.grid == null)
            {
                Console.WriteLine(" État null ou grille null");
                return;
            }

            score = state.score;
            gameOver = state.gameOver;
            scoreLabel.Text = $"Score: {score}";

            bestTile = 0;
            Console.WriteLine(" Mise à jour des tuiles:");
            
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    int value = state.GetCell(i, j);
                    if (value > bestTile) bestTile = value;
                    
                    tiles[i, j].Text = value == 0 ? "" : value.ToString();
                    
                    int colorIndex = value == 0 ? 0 : (int)Math.Log(value, 2);
                    colorIndex = Math.Min(colorIndex, tileColors.Length - 1);
                    tiles[i, j].BackColor = tileColors[colorIndex];
                    
                    tiles[i, j].ForeColor = value <= 4 ? 
                        Color.FromArgb(119, 110, 101) : Color.White;
                    
                    if (value > 0)
                        Console.WriteLine($"   [{i},{j}] = {value}");
                }
            }

            if (gameOver)
            {
                gameTimer.Stop();
                UpdateAPIScore(false);
                SaveCurrentGame();
                
                TimeSpan duration = DateTime.Now - gameStartTime;
                string message = $"🎮 GAME OVER!\n\n";
                message += $"Score final: {score}\n";
                message += $"Meilleure tuile: {bestTile}\n";
                message += $"Coups joués: {movesCount}\n";
                message += $"Temps: {duration:mm\\:ss}";

                if (bestTile >= 2048)
                    message = " VICTOIRE ! VOUS AVEZ ATTEINT 2048 !\n\n" + message;

                MessageBox.Show(message, bestTile >= 2048 ? "Victoire !" : "Partie terminée", 
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                startButton.Enabled = true;
                startButton.Text = "▶ REJOUER";
                resetButton.Enabled = false;
                gameStarted = false;
            }
        }

        private async void SaveCurrentGame()
        {
            if (string.IsNullOrEmpty(playerId)) return;

            try
            {
                int duration = (int)(DateTime.Now - gameStartTime).TotalSeconds;
                
                var data = new
                {
                    playerId = playerId,
                    score = score,
                    bestTile = bestTile,
                    moves = movesCount,
                    duration = duration
                };

                var json = JsonSerializer.Serialize(data);
                var content = new System.Net.Http.StringContent(json, Encoding.UTF8, "application/json");

                var response = await httpClient.PostAsync("http://localhost:8080/player/savegame", content);
                response.EnsureSuccessStatusCode();
                Console.WriteLine(" Partie sauvegardée en BDD");
            }
            catch (Exception ex)
            {
                Console.WriteLine($" Erreur sauvegarde: {ex.Message}");
            }
        }

        private async void UpdateAPIScore(bool isPlaying = true)
        {
            if (string.IsNullOrEmpty(playerId)) return;

            try
            {
                var data = new
                {
                    playerId = playerId,
                    score = score,
                    bestTile = bestTile,
                    isPlaying = isPlaying,
                    moves = movesCount
                };

                var content = new System.Net.Http.StringContent(
                    JsonSerializer.Serialize(data),
                    Encoding.UTF8,
                    "application/json"
                );

                var response = await httpClient.PostAsync("http://localhost:8080/player/update", content);
                
                if (response.IsSuccessStatusCode)
                {
                    var responseString = await response.Content.ReadAsStringAsync();
                    var result = JsonSerializer.Deserialize<JsonElement>(responseString);

                    if (result.TryGetProperty("rank", out var rankElement))
                    {
                        int rank = rankElement.GetInt32();
                        rankLabel.Text = $"Rang: #{rank}";
                        rankLabel.BackColor = rank == 1 ? Color.Gold : 
                                             rank == 2 ? Color.Silver :
                                             rank == 3 ? Color.FromArgb(205, 127, 50) :
                                             Color.FromArgb(143, 122, 102);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur mise à jour score: {ex.Message}");
            }
        }

        private async Task UpdateLeaderboard()
        {
            try
            {
                var response = await httpClient.GetStringAsync("http://localhost:8080/leaderboard");
                var result = JsonSerializer.Deserialize<JsonElement>(response);

                if (result.TryGetProperty("rankings", out var rankings))
                {
                    leaderboardListBox.Items.Clear();
                    
                    int totalPlayers = result.GetProperty("totalPlayers").GetInt32();
                    int activePlayers = result.GetProperty("activePlayers").GetInt32();
                    
                    leaderboardListBox.Items.Add($"══════════════════════════");
                    leaderboardListBox.Items.Add($"  👥 Joueurs: {activePlayers}/{totalPlayers}");
                    leaderboardListBox.Items.Add($"══════════════════════════");
                    leaderboardListBox.Items.Add("");

                    foreach (var player in rankings.EnumerateArray())
                    {
                        int rank = player.GetProperty("rank").GetInt32();
                        string name = player.GetProperty("name").GetString();
                        int playerScore = player.GetProperty("score").GetInt32();
                        int tile = player.GetProperty("bestTile").GetInt32();
                        bool playing = player.GetProperty("isPlaying").GetBoolean();

                        string medal = rank == 1 ? "🥇" : rank == 2 ? "🥈" : rank == 3 ? "🥉" : $"#{rank}";
                        string status = playing ? "▶" : "■";
                        string displayName = name.Length > 9 ? name.Substring(0, 9) : name.PadRight(9);
                        
                        leaderboardListBox.Items.Add($"{medal} {status} {displayName}");
                        leaderboardListBox.Items.Add($"     {playerScore,5} pts | {tile,4}");
                        leaderboardListBox.Items.Add("");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur classement: {ex.Message}");
            }
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            Console.WriteLine($" Touche pressée: {e.KeyCode} | GameStarted: {gameStarted} | GameOver: {gameOver}");
            
            if (!gameStarted)
            {
                Console.WriteLine(" Partie non démarrée - Cliquez sur COMMENCER d'abord");
                return;
            }
            
            if (gameOver)
            {
                Console.WriteLine(" Partie terminée - Cliquez sur REJOUER");
                return;
            }

            string command = null;

            switch (e.KeyCode)
            {
                case Keys.Up:
                    command = "MOVE|UP";
                    Console.WriteLine("⬆ Mouvement HAUT détecté");
                    break;
                case Keys.Down:
                    command = "MOVE|DOWN";
                    Console.WriteLine("⬇ Mouvement BAS détecté");
                    break;
                case Keys.Left:
                    command = "MOVE|LEFT";
                    Console.WriteLine("⬅ Mouvement GAUCHE détecté");
                    break;
                case Keys.Right:
                    command = "MOVE|RIGHT";
                    Console.WriteLine(" Mouvement DROITE détecté");
                    break;
            }

            if (command != null)
            {
                movesCount++;
                Console.WriteLine($" Envoi commande: {command} (Coup #{movesCount})");
                SendCommand(command);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else
            {
                Console.WriteLine($" Touche {e.KeyCode} non reconnue");
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);

            try
            {
                if (gameStarted && !gameOver)
                {
                    SaveCurrentGame();
                }

                isListeningUDP = false;
                udpCancellationTokenSource?.Cancel();
                
                leaderboardTimer?.Stop();
                gameTimer?.Stop();
                
                udpClient?.Close();
                httpClient?.Dispose();
                
                Console.WriteLine(" Ressources libérées correctement");
            }
            catch (Exception ex)
            {
                Console.WriteLine($" Erreur lors de la fermeture: {ex.Message}");
            }
        }
    }

    // ========== POINT D'ENTRÉE DE L'APPLICATION ==========
    static class Program
    {
        /// <summary>
        /// Point d'entrée principal de l'application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Une erreur critique s'est produite:\n\n{ex.Message}\n\nStackTrace:\n{ex.StackTrace}",
                    "Erreur Critique",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }
    }
}