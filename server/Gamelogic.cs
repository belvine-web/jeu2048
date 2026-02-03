using System;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;

namespace Game2048Server
{
    public class GameLogic
    {
        public int[,] Grid { get; private set; }
        public int Score { get; private set; }
        public bool GameOver { get; private set; }
        private Random random = new Random();

        public GameLogic()
        {
            Grid = new int[4, 4];
            Score = 0;
            GameOver = false;
            AddRandomTile();
            AddRandomTile();
        }

        public void Move(string direction)
        {
            if (GameOver) return;

            bool moved = false;

            switch (direction.ToUpper())
            {
                case "UP":
                    moved = MoveUp();
                    break;
                case "DOWN":
                    moved = MoveDown();
                    break;
                case "LEFT":
                    moved = MoveLeft();
                    break;
                case "RIGHT":
                    moved = MoveRight();
                    break;
            }

            if (moved)
            {
                AddRandomTile();
                CheckGameOver();
            }
        }

        private bool MoveLeft()
        {
            bool moved = false;
            for (int i = 0; i < 4; i++)
            {
                int[] row = new int[4];
                for (int j = 0; j < 4; j++)
                    row[j] = Grid[i, j];

                int[] newRow = ProcessLine(row);
                
                for (int j = 0; j < 4; j++)
                {
                    if (Grid[i, j] != newRow[j])
                        moved = true;
                    Grid[i, j] = newRow[j];
                }
            }
            return moved;
        }

        private bool MoveRight()
        {
            bool moved = false;
            for (int i = 0; i < 4; i++)
            {
                int[] row = new int[4];
                for (int j = 0; j < 4; j++)
                    row[j] = Grid[i, 3 - j];

                int[] newRow = ProcessLine(row);
                
                for (int j = 0; j < 4; j++)
                {
                    if (Grid[i, 3 - j] != newRow[j])
                        moved = true;
                    Grid[i, 3 - j] = newRow[j];
                }
            }
            return moved;
        }

        private bool MoveUp()
        {
            bool moved = false;
            for (int j = 0; j < 4; j++)
            {
                int[] col = new int[4];
                for (int i = 0; i < 4; i++)
                    col[i] = Grid[i, j];

                int[] newCol = ProcessLine(col);
                
                for (int i = 0; i < 4; i++)
                {
                    if (Grid[i, j] != newCol[i])
                        moved = true;
                    Grid[i, j] = newCol[i];
                }
            }
            return moved;
        }

        private bool MoveDown()
        {
            bool moved = false;
            for (int j = 0; j < 4; j++)
            {
                int[] col = new int[4];
                for (int i = 0; i < 4; i++)
                    col[i] = Grid[3 - i, j];

                int[] newCol = ProcessLine(col);
                
                for (int i = 0; i < 4; i++)
                {
                    if (Grid[3 - i, j] != newCol[i])
                        moved = true;
                    Grid[3 - i, j] = newCol[i];
                }
            }
            return moved;
        }

        private int[] ProcessLine(int[] line)
        {
            int[] result = new int[4];
            int[] compressed = line.Where(x => x != 0).ToArray();
            int pos = 0;

            for (int i = 0; i < compressed.Length; i++)
            {
                if (i < compressed.Length - 1 && compressed[i] == compressed[i + 1])
                {
                    result[pos] = compressed[i] * 2;
                    Score += result[pos];
                    i++;
                }
                else
                {
                    result[pos] = compressed[i];
                }
                pos++;
            }

            return result;
        }

        private void AddRandomTile()
        {
            var emptyCells = new List<(int, int)>();
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                    if (Grid[i, j] == 0)
                        emptyCells.Add((i, j));

            if (emptyCells.Count > 0)
            {
                var cell = emptyCells[random.Next(emptyCells.Count)];
                Grid[cell.Item1, cell.Item2] = random.Next(10) < 9 ? 2 : 4;
            }
        }

        private void CheckGameOver()
        {
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                    if (Grid[i, j] == 0)
                        return;

            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++)
                    if (Grid[i, j] == Grid[i, j + 1])
                        return;

            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 4; j++)
                    if (Grid[i, j] == Grid[i + 1, j])
                        return;

            GameOver = true;
        }

        // CORRECTION : Convertir grille 2D en tableau simple pour JSON
        public string GetState()
        {
            // Convertir int[4,4] en List<List<int>>
            var gridList = new List<List<int>>();
            for (int i = 0; i < 4; i++)
            {
                var row = new List<int>();
                for (int j = 0; j < 4; j++)
                {
                    row.Add(Grid[i, j]);
                }
                gridList.Add(row);
            }

            var state = new
            {
                grid = gridList,
                score = Score,
                gameOver = GameOver
            };
            
            return JsonSerializer.Serialize(state);
        }

        public void Reset()
        {
            Grid = new int[4, 4];
            Score = 0;
            GameOver = false;
            AddRandomTile();
            AddRandomTile();
        }
    }
}