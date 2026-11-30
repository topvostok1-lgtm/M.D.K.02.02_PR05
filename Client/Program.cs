using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Client
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== НАСТРОЙКА КЛИЕНТА ===");
            Console.Write("IP сервера (например, 127.0.0.1): ");
            string ip = Console.ReadLine();
            Console.Write("Порт сервера (например, 5000): ");
            int port = int.Parse(Console.ReadLine());
            Console.Write("Интервал подтверждения кода (сек): ");
            int heartbeatSec = int.Parse(Console.ReadLine());

            try
            {
                TcpClient tcp = new TcpClient();
                tcp.Connect(ip, port);
                var ep = (IPEndPoint)tcp.Client.LocalEndPoint;
                var stream = tcp.GetStream();
                var reader = new StreamReader(stream);
                var writer = new StreamWriter(stream) { AutoFlush = true };

                Console.WriteLine("Подключение к серверу...");

                // Запрос кода
                writer.WriteLine("REQUEST");
                string answer = reader.ReadLine();

                if (answer == "FULL")
                {
                    Console.WriteLine("Сервер переполнен — нет свободных лицензий.");
                    return;
                }
                if (answer == null || !answer.StartsWith("OK "))
                {
                    Console.WriteLine("Ошибка сервера: " + answer);
                    return;
                }

                string code = answer.Substring(3);
                DateTime connectedAt = DateTime.Now;
                Console.WriteLine("\nУспешно подключено! Ваш код: " + code);
                Console.WriteLine("IP клиента: " + ep.Address);
                Console.WriteLine("Порт клиента: " + ep.Port);
                Console.WriteLine("Время подключения: " + connectedAt.ToString("HH:mm:ss"));

                // Запуск фонового подтверждения
                Task.Run(() =>
                {
                    while (true)
                    {
                        Thread.Sleep(heartbeatSec * 1000);
                        try
                        {
                            writer.WriteLine("KEEPALIVE " + code);
                            string resp = reader.ReadLine();
                            if (resp == "VALID")
                            {
                                var dur = (DateTime.Now - connectedAt).TotalSeconds;
                                Console.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] Код подтверждён. В сети: " + dur.ToString("F0") + " сек.");
                            }
                            else
                            {
                                Console.WriteLine("Код недействителен или клиент заблокирован! Отключение...");
                                Environment.Exit(0);
                            }
                        }
                        catch
                        {
                            Console.WriteLine("Связь с сервером потеряна.");
                            Environment.Exit(0);
                        }
                    }
                });

                Console.WriteLine("\nНажмите Enter для выхода...");
                Console.ReadLine();
                writer.WriteLine("QUIT");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Ошибка подключения: " + ex.Message);
            }
        }
    }
}