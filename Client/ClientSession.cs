// ClientSession.cs
using System.IO;
using System.Net.Sockets;
using System;

public class ClientSession
{
    public string Code { get; set; } = "";
    public string Ip { get; set; } = "";
    public int Port { get; set; }
    public DateTime ConnectedAt { get; set; }
    public DateTime LastSeen { get; set; }
    public TcpClient Tcp { get; set; } = null!;
    public NetworkStream Stream { get; set; } = null!;
    public StreamReader Reader { get; set; } = null!;
    public StreamWriter Writer { get; set; } = null!;
    public bool Kicked { get; set; }
}