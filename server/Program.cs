using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;

namespace Game2048Server
{
    class Program
    {
        private static Dictionary<string, GameLogic> games = new Dictionary<string, GameLogic>();
        private static UdpClient udpServer;
        private static int port = 5000;

        static void Main(string[] args)
        {
            Console.WriteLine("=== Serveur 2048 UDP ===");
            Console.WriteLine($"Démarrage sur le port {port}...");
            
            udpServer = new UdpClient(port);
            Console.WriteLine("Serveur démarré. En attente de connexions...\n");

            IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, 0);

            while (true)
            {
                try
                {
                    byte[] data = udpServer.Receive(ref remoteEP);
                    string message = Encoding.UTF8.GetString(data);
                    
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Message reçu de {remoteEP}: {message}");

                    string response = ProcessMessage(message, remoteEP);
                    byte[] responseData = Encoding.UTF8.GetBytes(response);
                    
                    udpServer.Send(responseData, responseData.Length, remoteEP);
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Réponse envoyée: {response.Substring(0, Math.Min(50, response.Length))}...\n");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Erreur: {ex.Message}");
                }
            }
        }

        static string ProcessMessage(string message, IPEndPoint client)
        {
            string clientId = $"{client.Address}:{client.Port}";
            string[] parts = message.Split('|');
            string command = parts[0].ToUpper();

            try
            {
                switch (command)
                {
                    case "NEW":
                        games[clientId] = new GameLogic();
                        return "OK|" + games[clientId].GetState();

                    case "MOVE":
                        if (parts.Length < 2)
                            return "ERROR|Direction manquante";
                        
                        if (!games.ContainsKey(clientId))
                            return "ERROR|Aucune partie en cours";

                        games[clientId].Move(parts[1]);
                        return "OK|" + games[clientId].GetState();

                    case "STATE":
                        if (!games.ContainsKey(clientId))
                            return "ERROR|Aucune partie en cours";
                        
                        return "OK|" + games[clientId].GetState();

                    case "RESET":
                        if (games.ContainsKey(clientId))
                            games[clientId].Reset();
                        else
                            games[clientId] = new GameLogic();
                        
                        return "OK|" + games[clientId].GetState();

                    case "QUIT":
                        if (games.ContainsKey(clientId))
                            games.Remove(clientId);
                        return "OK|Session terminée";

                    default:
                        return "ERROR|Commande inconnue";
                }
            }
            catch (Exception ex)
            {
                return $"ERROR|{ex.Message}";
            }
        }
    }
}