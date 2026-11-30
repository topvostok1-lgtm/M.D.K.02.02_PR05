using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace ManagerLicense
{
    class Program
    {
        static string serverIp = "127.0.0.1";
        static int serverPort = 5000;
        static int maxClients = 2;
        static int codeLifetime = 120;

        static Dictionary<string, ClientSession> sessions = new Dictionary<string, ClientSession>();
        static object lockObj = new object();

        class ClientSession
        {
            public string Code { get; set; }
            public string Ip { get; set; }
            public int Port { get; set; }
            public DateTime ConnectedAt { get; set; }
            public TcpClient Tcp { get; set; }
        }

        static void Main(string[] args)
        {
            Console.WriteLine("=== НАСТРОЙКА СЕРВЕРА ===");
            Console.Write("Please provide the IP address of the license server: ");
            serverIp = Console.ReadLine();
            Console.Write("Please specify the license server port: ");
            serverPort = int.Parse(Console.ReadLine());
            Console.Write("Please indicate the largest number of clients: ");
            maxClients = int.Parse(Console.ReadLine());
            Console.Write("Specify the token lifetime: ");
            codeLifetime = int.Parse(Console.ReadLine());

            Console.WriteLine("To change, write the command: /config");
            Console.WriteLine("Commands to connect to the server:");
            PrintHelp();

            // Запускаем сервер в фоне
            TcpListener listener = new TcpListener(IPAddress.Parse(serverIp), serverPort);
            listener.Start();
            Console.WriteLine("[System] Server started on " + serverIp + ":" + serverPort);

            Task.Run(() => AcceptClients(listener));
            Task.Run(() => MonitorTimeouts());

            // Основной цикл команд
            while (true)
            {
                string input = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(input)) continue;
                input = input.Trim().ToLower();

                if (input == "/help")
                {
                    PrintHelp();
                }
                else if (input == "/config")
                {
                    Console.WriteLine("--- Changing configuration ---");
                    Console.Write("New IP: "); serverIp = Console.ReadLine();
                    Console.Write("New Port: "); serverPort = int.Parse(Console.ReadLine());
                    Console.Write("New max clients: "); maxClients = int.Parse(Console.ReadLine());
                    Console.Write("New token lifetime: "); codeLifetime = int.Parse(Console.ReadLine());
                    Console.WriteLine("[System] Config updated.");
                }
                else if (input == "/status")
                {
                    lock (lockObj)
                    {
                        Console.WriteLine("Client count: " + sessions.Count);
                        Console.WriteLine("--------------------------------------------------");
                        foreach (var s in sessions.Values)
                        {
                            var dur = (DateTime.Now - s.ConnectedAt).TotalSeconds;
                            Console.WriteLine("Client: " + s.Code + ", time connection: " + s.ConnectedAt.ToString("HH:mm:ss dd.MM") + ", duration: " + dur.ToString("F0"));
                        }
                        Console.WriteLine("--------------------------------------------------");
                    }
                }
                else if (input.StartsWith("/disconnect "))
                {
                    string code = input.Substring(12).Trim();
                    lock (lockObj)
                    {
                        if (sessions.ContainsKey(code))
                        {
                            ClientSession s = sessions[code];
                            try { s.Tcp.Close(); } catch { }
                            sessions.Remove(code);
                            Console.WriteLine("Client: " + code + " disconnected from server");
                        }
                        else
                        {
                            Console.WriteLine("Client not found.");
                        }
                    }
                }
                else
                {
                    Console.WriteLine("Unknown command. Type /help");
                }
            }
        }

        static void PrintHelp()
        {
            Console.WriteLine("/config - set initial settings");
            Console.WriteLine("/status - list of users connected to the server");
            Console.WriteLine("/disconnect <code> - disconnecting users from the server");
        }

        static void AcceptClients(TcpListener listener)
        {
            while (true)
            {
                try
                {
                    TcpClient tcp = listener.AcceptTcpClient();
                    Task.Run(() => HandleClient(tcp));
                }
                catch { }
            }
        }

        static void HandleClient(TcpClient tcp)
        {
            var ep = (IPEndPoint)tcp.Client.RemoteEndPoint;
            var stream = tcp.GetStream();
            var reader = new StreamReader(stream);
            var writer = new StreamWriter(stream) { AutoFlush = true };
            ClientSession session = null;

            try
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line == "/connect" || line == "REQUEST")
                    {
                        lock (lockObj)
                        {
                            if (sessions.Count >= maxClients)
                            {
                                writer.WriteLine("FULL");
                                break;
                            }

                            string code = Guid.NewGuid().ToString("N").Substring(0, 8);
                            session = new ClientSession
                            {
                                Code = code,
                                Ip = ep.Address.ToString(),
                                Port = ep.Port,
                                ConnectedAt = DateTime.Now,
                                Tcp = tcp
                            };
                            sessions[code] = session;
                            writer.WriteLine("OK " + code);
                            Console.WriteLine("New user connected: " + code);
                        }
                    }
                    else if (line.StartsWith("KEEPALIVE "))
                    {
                        string code = line.Substring(10).Trim();
                        lock (lockObj)
                        {
                            if (sessions.ContainsKey(code))
                            {
                                writer.WriteLine("VALID");
                            }
                            else
                            {
                                writer.WriteLine("INVALID");
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                lock (lockObj)
                {
                    if (session != null && sessions.ContainsKey(session.Code))
                    {
                        sessions.Remove(session.Code);
                        Console.WriteLine("Client: " + session.Code + " disconnected (connection lost)");
                    }
                }
                try { tcp.Close(); } catch { }
            }
        }

        static void MonitorTimeouts()
        {
            while (true)
            {
                Thread.Sleep(1000);
                
            }
        }
    }
}