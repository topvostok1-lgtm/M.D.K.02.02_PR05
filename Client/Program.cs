using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Server
{
    public class ClientSession
    {
        public string Code { get; set; }
        public string Ip { get; set; }
        public int Port { get; set; }
        public DateTime ConnectedAt { get; set; }
        public DateTime LastSeen { get; set; }
        public TcpClient Tcp { get; set; }
        public StreamWriter Writer { get; set; }
        public bool Kicked { get; set; }
    }

    class Program
    {
        static ConcurrentDictionary<string, ClientSession> sessions = new ConcurrentDictionary<string, ClientSession>();
        static int maxClients = 5;
        static int codeLifetimeSec = 60;

        static void Main(string[] args)
        {
            Console.WriteLine("=== НАСТРОЙКА СЕРВЕРА ===");
            Console.Write("IP сервера (например, 127.0.0.1): ");
            string ip = Console.ReadLine();
            Console.Write("Порт сервера (например, 5000): ");
            int port = int.Parse(Console.ReadLine());
            Console.Write("Максимум клиентов (лицензий): ");
            maxClients = int.Parse(Console.ReadLine());
            Console.Write("Время жизни кода (сек): ");
            codeLifetimeSec = int.Parse(Console.ReadLine());
            Console.Write("Интервал подтверждения (сек): ");
            int heartbeatSec = int.Parse(Console.ReadLine());

            TcpListener listener = new TcpListener(IPAddress.Parse(ip), port);
            listener.Start();
            Console.WriteLine($"\nСервер запущен на {ip}:{port}");

            // Приём подключений
            Task.Run(() =>
            {
                while (true)
                {
                    TcpClient client = listener.AcceptTcpClient();
                    Task.Run(() => HandleClient(client));
                }
            });

            // Фоновый монитор (отключает по времени)
            Task.Run(() =>
            {
                while (true)
                {
                    Thread.Sleep(1000);
                    DateTime now = DateTime.Now;
                    foreach (var s in sessions.Values.ToList())
                    {
                        if ((now - s.LastSeen).TotalSeconds > codeLifetimeSec)
                        {
                            sessions.TryRemove(s.Code, out _);
                            try { s.Tcp.Close(); } catch { }
                            Console.WriteLine($"[TIMEOUT] Клиент {s.Code} отключён по времени.");
                        }
                    }
                }
            });

            // Команды администратора
            Console.WriteLine("\nДоступные команды: list | kick <код> | help");
            while (true)
            {
                string cmd = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(cmd)) continue;
                cmd = cmd.Trim().ToLower();

                if (cmd == "list")
                {
                    Console.WriteLine("Код      | IP:порт              | Время подключения   | Длительность");
                    Console.WriteLine("---------+----------------------+---------------------+-------------");
                    foreach (var s in sessions.Values.OrderBy(v => v.ConnectedAt))
                    {
                        var dur = (DateTime.Now - s.ConnectedAt).TotalSeconds;
                        Console.WriteLine($"{s.Code,-8} | {s.Ip + ":" + s.Port,-20} | {s.ConnectedAt:HH:mm:ss}          | {dur,5:F0} сек");
                    }
                    Console.WriteLine($"Всего клиентов: {sessions.Count}/{maxClients}");
                }
                else if (cmd.StartsWith("kick "))
                {
                    string code = cmd.Substring(5).Trim();
                    if (sessions.TryRemove(code, out var s))
                    {
                        s.Kicked = true;
                        try { s.Tcp.Close(); } catch { }
                        Console.WriteLine($"Клиент {code} отключён администратором.");
                    }
                    else Console.WriteLine("Код не найден.");
                }
                else if (cmd == "help") Console.WriteLine("list | kick <код>");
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
                    if (line == "REQUEST")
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
                            LastSeen = DateTime.Now,
                            Tcp = tcp,
                            Writer = writer
                        };
                        sessions[code] = session;
                        writer.WriteLine("OK " + code);
                        Console.WriteLine($"[CONNECT] Новый клиент: {code} {session.Ip}:{session.Port}");
                    }
                    else if (line.StartsWith("KEEPALIVE "))
                    {
                        string code = line.Substring(10).Trim();
                        if (sessions.TryGetValue(code, out var s) && !s.Kicked &&
                            (DateTime.Now - s.LastSeen).TotalSeconds <= codeLifetimeSec)
                        {
                            s.LastSeen = DateTime.Now;
                            writer.WriteLine("VALID");
                        }
                        else
                        {
                            writer.WriteLine("INVALID");
                            sessions.TryRemove(code, out _);
                            break;
                        }
                    }
                    else if (line == "QUIT") break;
                }
            }
            catch { }
            finally
            {
                if (session != null) sessions.TryRemove(session.Code, out _);
                try { tcp.Close(); } catch { }
            }
        }
    }
}