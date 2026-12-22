using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TVSlagalica.Models;
using TVSlagalica.Network;

namespace TVSlagalica.Games
{

    public class SpojniceIgra
    {
        public string[] LevaKolona { get; private set; }
        public string[] DesnaKolona { get; private set; }
        public bool[] ReseniParovi { get; private set; }
        public int[] Resenja { get; private set; } 

        private readonly Random _rng = new Random();

        public void NapraviKolone(string putanja)
        {
            var levo = new List<string>();
            var desno = new List<string>();

            foreach (string raw in File.ReadAllLines(putanja, Encoding.UTF8))
            {
                string linija = raw.Trim();
                if (string.IsNullOrWhiteSpace(linija) || linija.StartsWith("#")) continue;

                string[] delovi = linija.Split('|');
                if (delovi.Length >= 2)
                {
                    levo.Add(delovi[0].Trim());
                    desno.Add(delovi[1].Trim());
                }
            }

            int n = Math.Min(4, levo.Count);
            LevaKolona = levo.Take(n).ToArray();
            var desnoOriginal = desno.Take(n).ToList();
            var desnoIzmesano = desnoOriginal.ToList();

            if (n > 1)
            {
                int pokusaji = 0;
                do
                {
                    for (int i = desnoIzmesano.Count - 1; i > 0; i--)
                    {
                        int j = _rng.Next(i + 1);
                        string tmp = desnoIzmesano[i];
                        desnoIzmesano[i] = desnoIzmesano[j];
                        desnoIzmesano[j] = tmp;
                    }
                    pokusaji++;
                } while (pokusaji < 15 && desnoIzmesano.SequenceEqual(desnoOriginal));
            }

            DesnaKolona = desnoIzmesano.ToArray();
            ReseniParovi = new bool[n];
            Resenja = new int[n];

            for (int i = 0; i < n; i++)
            {
                Resenja[i] = Array.IndexOf(DesnaKolona, desnoOriginal[i]) + 1;
            }
        }

        public bool ProveriPar(int indeksLevo, int pozicijaDesno)
        {
            if (indeksLevo < 0 || indeksLevo >= Resenja.Length) return false;
            return Resenja[indeksLevo] == pozicijaDesno;
        }

        public void Pokreni(List<Igrac> igraci, int indeksIgre)
        {
            string putanja = NadjiFajl(Path.Combine("Data", "spojnice.txt"));
            if (putanja == null)
            {
                foreach (var ig in igraci)
                    MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "INFO|Nema podataka za Spojnice.");
                return;
            }

            NapraviKolone(putanja);
            int n = LevaKolona.Length;

            foreach (var ig in igraci)
            {
                MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"IGRA|SPOJNICE|Spoji pojmove sa leve strane sa opisima sa desne (1-{n}):");
                MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "STAVKA|LEVO|--- POJMOVI ---");
                for (int i = 0; i < n; i++)
                    MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"STAVKA|{i + 1}|{LevaKolona[i]}");

                MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "STAVKA|DESNO|--- OPISI ---");
                for (int i = 0; i < n; i++)
                    MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"STAVKA|{i + 1}|{DesnaKolona[i]}");
            }

            for (int i = 0; i < n; i++)
            {
                foreach (var ig in igraci)
                    MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"PITANJE|Unesi poziciju (1-{n}) za: {LevaKolona[i]}");

                var redosled = new List<Igrac>();
                var odgovori = new Dictionary<int, string>();

                while (odgovori.Count < igraci.Count)
                {
                    foreach (var ig in igraci)
                    {
                        if (odgovori.ContainsKey(ig.Id)) continue;
                        var linije = MrezniHelper.ProcitajLinijePolling(ig);
                        if (linije.Count > 0)
                        {
                            odgovori[ig.Id] = linije[0];
                            redosled.Add(ig);
                        }
                    }
                    Thread.Sleep(50);
                }

                for (int r = 0; r < redosled.Count; r++)
                {
                    var ig = redosled[r];
                    if (int.TryParse(odgovori[ig.Id].Trim(), out int izbor) && ProveriPar(i, izbor))
                    {
                        ReseniParovi[i] = true;
                        double faktor = Math.Max(0.1, 1.0 - 0.15 * r); // -15% po mestu kašnjenja
                        double poeni = Math.Round(2.0 * faktor, 2);
                        ig.PoeniPoIgri[indeksIgre] += poeni;
                        MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"INFO|Tačno! +{poeni:0.##} poena.");
                    }
                    else
                    {
                        MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "INFO|Netačno! (0 poena)");
                    }
                }
            }

            // Slanje nerazrešenih pojmova sa rešenjima
            var nerazreseni = new List<string>();
            for (int i = 0; i < n; i++)
            {
                if (!ReseniParovi[i])
                    nerazreseni.Add($"{LevaKolona[i]} -> {Resenja[i]} ({DesnaKolona[Resenja[i] - 1]})");
            }

            if (nerazreseni.Count > 0)
            {
                foreach (var ig in igraci)
                {
                    MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "INFO|Nerazrešeni pojmovi:");
                    foreach (var s in nerazreseni)
                        MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "INFO|  " + s);
                }
            }
        }

        private static string NadjiFajl(string relativna)
        {
            string[] kandidati = {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativna),
                Path.Combine(Directory.GetCurrentDirectory(), relativna),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", relativna)
            };
            foreach (var k in kandidati)
            {
                string full = Path.GetFullPath(k);
                if (File.Exists(full)) return full;
            }
            return null;
        }
    }
}
