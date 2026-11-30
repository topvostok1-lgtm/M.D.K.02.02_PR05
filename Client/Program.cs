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
        static string serverIp = "127.0.0.1";
        static int serverPort = 5000;
        static int heartbeatSec = 5;

        static TcpClient tcp;
        static StreamReader reader;
        static StreamWriter writer;
        static string myCode = "";
        static DateTime connectedAt;
        static bool isConnected = false;
        static CancellationTokenSource cts = new CancellationTokenSource();

        static void Main(string[] args)
        {
            Console.WriteLine("=== НАСТРОЙКА КЛИЕНТА ===");
            Console.Write("Please provide the IP address of the license server: ");
            serverIp = Console.ReadLine();
            Console.Write("Please specify the license server port: ");
            serverPort = int.Parse(Console.ReadLine());
            Console.WriteLine("To change, write the command: /config");

            Console.WriteLine("Commands to connect to the server:");
            PrintHelp();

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
                    Console.Write("New heartbeat (sec): "); heartbeatSec = int.Parse(Console.ReadLine());
                    Console.WriteLine("[System] Config updated.");
                }
                else if (input == "/connect")
                {
                    if (isConnected) { Console.WriteLine("You are already connected."); continue; }

                    try
                    {
                        tcp = new TcpClient();
                        tcp.Connect(serverIp, serverPort);
                        reader = new StreamReader(tcp.GetStream());
                        writer = new StreamWriter(tcp.GetStream()) { AutoFlush = true };

                        writer.WriteLine("/connect");
                        string ans = reader.ReadLine();

                        if (ans == "FULL")
                        {
                            Console.WriteLine("Connection failed: No available licenses.");
                            tcp.Close();
                            continue;
                        }

                        if (ans != null && ans.StartsWith("OK "))
                        {
                            myCode = ans.Substring(3);
                            connectedAt = DateTime.Now;
                            isConnected = true;

                            // Отменяем старый поток проверки
                            cts.Cancel();
                            cts = new CancellationTokenSource();
                            var token = cts.Token;

                            Console.WriteLine("Connection to server successful");
                            Console.WriteLine("Received connection token: " + myCode);

                            Task.Run(() => HeartbeatLoop(token));
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("Connection error: " + ex.Message);
                    }
                }
                else if (input == "/status")
                {
                    if (!isConnected) { Console.WriteLine("Not connected."); continue; }
                    var dur = (DateTime.Now - connectedAt).TotalSeconds;
                    Console.WriteLine("Client: " + myCode + ", time connection: " + connectedAt.ToString("HH:mm:ss dd.MM") + ", duration: " + dur.ToString("F0"));
                }
                else if (input == "/disconnect")
                {
                    if (!isConnected) { Console.WriteLine("Not connected."); continue; }
                    isConnected = false;
                    cts.Cancel();
                    try { tcp.Close(); } catch { }
                    Console.WriteLine("The client is disconnected from the server");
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
            Console.WriteLine("/connect - connection to the server");
            Console.WriteLine("/status - status of your connection");
            Console.WriteLine("/disconnect - disconnect from the server");
        }

        static void HeartbeatLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested && isConnected)
            {
                if (token.WaitHandle.WaitOne(heartbeatSec * 1000))
                {
                    break;
                }

                if (!isConnected) break;

                try
                {
                    writer.WriteLine("KEEPALIVE " + myCode);
                    string resp = reader.ReadLine();

                    if (resp != "VALID")
                    {
                        Console.WriteLine("\n[Server] Token is invalid or you have been disconnected.");
                        isConnected = false;
                        tcp.Close();
                        break;
                    }
                }
                catch
                {
                    Console.WriteLine("\n[System] Connection lost.");
                    isConnected = false;
                    break;
                }
            }
        }
    }
}