using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TVSlagalica.Games;
using TVSlagalica.Models;
using TVSlagalica.Network;

namespace TVSlagalica
{
    internal class Program
    {
        private const int UdpPort = 5001;
        private const int TcpPort = 5000;

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.Title = "TV Slagalica - Server";

            Socket udpSocket = null;
            Socket tcpListener = null;
            var registrovani = new List<Igrac>();

            try
            {
                udpSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                udpSocket.Bind(new IPEndPoint(IPAddress.Any, UdpPort));

                tcpListener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                tcpListener.Bind(new IPEndPoint(IPAddress.Any, TcpPort));
                tcpListener.Listen(10);

                Console.WriteLine($"[SERVER] UDP prijava na portu {UdpPort}, TCP igra na portu {TcpPort}.");
                Console.Write("Koliko igrača očekuješ (1 za trening, 2 za meč)? ");
                int brojIgraca = int.TryParse(Console.ReadLine(), out int b) && b >= 1 ? b : 2;

                int sledeciId = 1;

                // 1. UDP PRIJAVA
                while (registrovani.Count < brojIgraca)
                {
                    if (!udpSocket.Poll(100000, SelectMode.SelectRead))
                        continue;

                    try
                    {
                        byte[] buf = new byte[1024];
                        EndPoint klijentEp = new IPEndPoint(IPAddress.Any, 0);
                        int n = udpSocket.ReceiveFrom(buf, ref klijentEp);
                        string poruka = Encoding.UTF8.GetString(buf, 0, n).Trim();

                        if (!poruka.StartsWith("PRIJAVA:", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string sadrzaj = poruka.Substring("PRIJAVA:".Length).Trim();
                        string[] delovi = sadrzaj.Split(',');
                        if (delovi.Length < 2)
                            continue;

                        string ime = delovi[0].Trim();
                        var igre = delovi.Skip(1)
                            .Select(x => x.Trim().ToLower())
                            .Where(x => x == "sl" || x == "sp" || x == "kzz")
                            .ToList();

                        if (igre.Count == 0)
                            igre = new List<string> { "sl", "sp", "kzz" };

                        var igrac = new Igrac(sledeciId++, ime, igre);
                        registrovani.Add(igrac);

                        string lokalniIp = DobijLokalniIp();
                        string odgovor = $"TCP|{lokalniIp}|{TcpPort}|{igrac.Id}";
                        byte[] odgBytes = Encoding.UTF8.GetBytes(odgovor);
                        udpSocket.SendTo(odgBytes, klijentEp);

                        Console.WriteLine($"[UDP] Prijavljen: {ime} (ID={igrac.Id}), igre: {string.Join(",", igre)}");
                    }
                    catch (SocketException ex)
                    {
                        Console.WriteLine($"[UDP-WARN] {ex.Message}");
                    }
                }

                // 2. TCP POVEZIVANJE + POZDRAV
                int povezano = 0;
                while (povezano < brojIgraca)
                {
                    if (!tcpListener.Poll(100000, SelectMode.SelectRead))
                        continue;

                    Socket klijent = tcpListener.Accept();
                    var igrac = registrovani[povezano++];
                    igrac.TcpKlijent = klijent;

                    string pozdrav = brojIgraca == 1
                        ? $"Dobrodošli u trening igru kviza TV Slagalica, današnji takmičar je {igrac.Ime}"
                        : $"Dobrodošli u igru kviza TV Slagalica, današnji takmičar je {igrac.Ime}";

                    MrezniHelper.PosaljiLiniju(klijent, $"INFO|{pozdrav}");
                    Console.WriteLine($"[TCP] Povezan: {igrac.Ime}");
                }

                // 3. ČEKANJE NA "SPREMAN" (polling)
                Console.WriteLine("[SERVER] Čekam poruku SPREMAN od svih igrača...");
                while (registrovani.Any(i => !i.Spreman))
                {
                    foreach (var ig in registrovani)
                    {
                        if (ig.Spreman) continue;

                        if (ig.TcpKlijent == null || !ig.TcpKlijent.Connected)
                        {
                            Console.WriteLine($"[TCP-ERR] {ig.Ime} je izgubio vezu pre SPREMAN.");
                            return;
                        }

                        var linije = MrezniHelper.ProcitajLinijePolling(ig);
                        foreach (var l in linije)
                        {
                            string cisto = l.Trim();
                            Console.WriteLine($"[TCP-RX] {ig.Ime}: [{cisto}]");
                            if (cisto.IndexOf("SPREMAN", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                ig.Spreman = true;
                                Console.WriteLine($"[TCP] {ig.Ime} je SPREMAN.");
                                break;
                            }
                        }
                    }
                    Thread.Sleep(50);
                }
                Console.WriteLine("[SERVER] Svi spremni, krećem na igre.");

                // 4. POKRETANJE IGARA
                var redosledIgara = registrovani[0].IzabraneIgre;
                for (int i = 0; i < redosledIgara.Count; i++)
                {
                    foreach (var ig in registrovani)
                    {
                        double[] poeni = ig.PoeniPoIgri ?? Array.Empty<double>();
                        if (poeni.Length <= i)
                        {
                            Array.Resize(ref poeni, i + 1);
                            ig.PoeniPoIgri = poeni;
                        }
                    }

                    string kod = redosledIgara[i];
                    Console.WriteLine($"[MEČ] Pokrećem igru #{i + 1}: {kod}");

                    if (kod == "sl")
                        new SlagalicaIgra().Pokreni(registrovani, i);
                    else if (kod == "sp")
                        new SpojniceIgra().Pokreni(registrovani, i);
                    else if (kod == "kzz")
                        new KoZnaZnaIgra().Pokreni(registrovani, i);
                }

                // 5. KONAČNA TABELA I POBEDNIK
                var rangLista = registrovani
                    .OrderByDescending(i => i.UkupnoPoena)
                    .ThenByDescending(i => i.PoeniSlagalica)
                    .ToList();

                Console.WriteLine("\n===== KONAČNA TABELA =====");
                foreach (var ig in rangLista)
                {
                    Console.WriteLine($"{ig.Ime} | Ukupno: {ig.UkupnoPoena:0.##} | Slagalica: {ig.PoeniSlagalica:0.##}");
                }

                string rezTekst = string.Join(" | ", rangLista.Select(i => $"{i.Ime}: {i.UkupnoPoena:0.##}"));
                if (rangLista.Count == 1)
                {
                    MrezniHelper.PosaljiLiniju(rangLista[0].TcpKlijent, $"KRAJ|Trening završen! {rezTekst}");
                }
                else
                {
                    var pobednik = rangLista[0];
                    foreach (var ig in rangLista)
                    {
                        string status = (ig.Id == pobednik.Id) ? "POBEDNIK" : "GUBITNIK";
                        MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"KRAJ|{status}! ({rezTekst})");
                    }
                }

                Console.WriteLine("\nPritisni Enter za izlaz...");
                Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FATAL] {ex}");
                Console.ReadLine();
            }
            finally
            {
                foreach (var ig in registrovani)
                {
                    try { ig.TcpKlijent?.Close(); } catch { }
                }
                try { tcpListener?.Close(); } catch { }
                try { udpSocket?.Close(); } catch { }
            }
        }

        private static string DobijLokalniIp()
        {
            foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                    return ip.ToString();
            }
            return "127.0.0.1";
        }
    }
}
