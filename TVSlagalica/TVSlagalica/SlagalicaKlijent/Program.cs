using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace SlagalicaKlijent
{
    internal class Program
    {
        private const int UdpDiscoveryPort = 5001;

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
            Console.Title = "TV Slagalica - Klijent";

            IspisiBaner();
            Console.Write("Unesi svoje ime: ");
            string ime = (Console.ReadLine() ?? "Takmičar").Trim();
            Console.Title = $"TV Slagalica - {ime}";

            Console.Write("Unesi igre (sl, sp, kzz odvojene zarezom, npr. sl,sp,kzz): ");
            string igre = (Console.ReadLine() ?? "sl,sp,kzz").Trim();

            string tcpIp;
            int tcpPort;
            if (!PrijaviSeUdp($"PRIJAVA: {ime}, {igre}", out tcpIp, out tcpPort))
            {
                tcpIp = "127.0.0.1";
                tcpPort = 5000;
            }

            try
            {
                using (var client = new TcpClient())
                {
                    client.Connect(IPAddress.Parse(tcpIp), tcpPort);
                    NetworkStream stream = client.GetStream();
                    var reader = new StreamReader(stream, Encoding.UTF8);
                    var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

                    // Čim se dobije pozdravna poruka, šalje se SPREMAN
                    string pozdrav = reader.ReadLine();
                    if (!string.IsNullOrEmpty(pozdrav))
                        IspisiSaBojom("  " + pozdrav.Replace("INFO|", ""), ConsoleColor.Yellow);

                    Console.Write("Pritisni Enter za slanje poruke SPREMAN...");
                    Console.ReadLine();
                    writer.WriteLine("SPREMAN");

                    string linija;
                    while ((linija = reader.ReadLine()) != null)
                    {
                        if (linija.StartsWith("IGRA|"))
                        {
                            string[] d = linija.Split('|');
                            string igra = d.Length > 1 ? d[1].Replace("_", " ") : "RUNDA";
                            string opis = d.Length > 2 ? d[2] : "";
                            Console.WriteLine();
                            IspisiSaBojom($"════════════════ {igra} ════════════════", ConsoleColor.Cyan);
                            if (!string.IsNullOrWhiteSpace(opis))
                                IspisiSaBojom(opis, ConsoleColor.DarkCyan);
                        }
                        else if (linija.StartsWith("STAVKA|"))
                        {
                            string[] d = linija.Split('|');
                            if (d.Length >= 3 && (d[1] == "LEVO" || d[1] == "DESNO" || d[1] == "SLOVA"))
                                IspisiSaBojom("  " + d[2], ConsoleColor.White);
                            else if (d.Length >= 3)
                                IspisiSaBojom($"  {d[1]}. {d[2]}", ConsoleColor.Gray);
                        }
                        else if (linija.StartsWith("PITANJE|"))
                        {
                            string pitanje = linija.Substring("PITANJE|".Length);
                            Console.WriteLine();
                            IspisiSaBojom("┌─ PITANJE ─────────────────────────────────────", ConsoleColor.White);
                            IspisiSaBojom("│ " + pitanje, ConsoleColor.White);
                            Console.Write("└─ Odgovor > ");
                            string odg = Console.ReadLine() ?? "";
                            writer.WriteLine(odg);
                        }
                        else if (linija.StartsWith("INFO|"))
                        {
                            string info = linija.Substring("INFO|".Length);
                            ConsoleColor boja = ConsoleColor.Yellow;
                            if (info.StartsWith("Tačno", StringComparison.OrdinalIgnoreCase) ||
                                info.StartsWith("Tacno", StringComparison.OrdinalIgnoreCase) ||
                                info.Contains("prihvaćena") || info.Contains("bonus"))
                                boja = ConsoleColor.Green;
                            else if (info.StartsWith("Netačno", StringComparison.OrdinalIgnoreCase) ||
                                     info.StartsWith("Netacno", StringComparison.OrdinalIgnoreCase) ||
                                     info.Contains("nije validna"))
                                boja = ConsoleColor.Red;

                            IspisiSaBojom("  " + info, boja);
                        }
                        else if (linija.StartsWith("KRAJ|"))
                        {
                            Console.WriteLine();
                            IspisiSaBojom("╔══════════════════════════════════════════════╗", ConsoleColor.Magenta);
                            IspisiSaBojom("║                 KRAJ PARTIJE                 ║", ConsoleColor.Magenta);
                            IspisiSaBojom("╠══════════════════════════════════════════════╣", ConsoleColor.Magenta);
                            IspisiSaBojom("║ " + linija.Substring(5).PadRight(44).Substring(0, 44) + " ║", ConsoleColor.Magenta);
                            IspisiSaBojom("╚══════════════════════════════════════════════╝", ConsoleColor.Magenta);
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                IspisiSaBojom("[GREŠKA] " + ex.Message, ConsoleColor.Red);
            }

            Console.WriteLine();
            IspisiSaBojom("Pritisni Enter za zatvaranje...", ConsoleColor.DarkGray);
            Console.ReadLine();
        }

        private static bool PrijaviSeUdp(string poruka, out string ip, out int port)
        {
            ip = null;
            port = 5000;
            try
            {
                using (var udp = new UdpClient())
                {
                    udp.EnableBroadcast = true;
                    udp.Client.ReceiveTimeout = 2000;
                    byte[] data = Encoding.UTF8.GetBytes(poruka);
                    udp.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, UdpDiscoveryPort));

                    IPEndPoint remote = null;
                    byte[] odg = udp.Receive(ref remote);
                    string tekst = Encoding.UTF8.GetString(odg);
                    if (tekst.StartsWith("TCP|"))
                    {
                        string[] delovi = tekst.Split('|');
                        if (delovi.Length >= 3 && int.TryParse(delovi[2], out int p))
                        {
                            ip = delovi[1];
                            port = p;
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static void IspisiBaner()
        {
            IspisiSaBojom("╔══════════════════════════════════════════════╗", ConsoleColor.Cyan);
            IspisiSaBojom("║               TV SLAGALICA                   ║", ConsoleColor.Cyan);
            IspisiSaBojom("╚══════════════════════════════════════════════╝", ConsoleColor.Cyan);
        }

        private static void IspisiSaBojom(string tekst, ConsoleColor boja)
        {
            ConsoleColor prev = Console.ForegroundColor;
            Console.ForegroundColor = boja;
            Console.WriteLine(tekst);
            Console.ForegroundColor = prev;
        }
    }
}
