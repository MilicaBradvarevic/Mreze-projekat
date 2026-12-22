using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TVSlagalica.Models;
using TVSlagalica.Network;

namespace TVSlagalica.Games
{

    public class KoZnaZnaIgra
    {
        public string TekucePitanje { get; private set; }
        public string TacanOdgovor { get; private set; }
        public Dictionary<string, List<string>> SvaPitanja { get; private set; } = new Dictionary<string, List<string>>();

        public void UcitavanjePitanja(string putanja)
        {
            SvaPitanja.Clear();
            foreach (string raw in File.ReadAllLines(putanja, Encoding.UTF8))
            {
                string linija = raw.Trim();
                if (string.IsNullOrWhiteSpace(linija) || linija.StartsWith("#")) continue;

                // Format: Pitanje|Odgovor1;Odgovor2...
                string[] delovi = linija.Split('|');
                if (delovi.Length >= 2)
                {
                    string pitanje = delovi[0].Trim();
                    var odgovori = delovi[1].Split(';')
                        .Select(o => o.Trim().ToLower())
                        .Where(o => !string.IsNullOrEmpty(o))
                        .ToList();

                    if (odgovori.Count > 0)
                        SvaPitanja[pitanje] = odgovori;
                }
            }
        }

        public bool ProveriTacanOdgovor(string odgovor)
        {
            string cist = (odgovor ?? "").Trim().ToLower();
            if (string.IsNullOrEmpty(TekucePitanje) || !SvaPitanja.ContainsKey(TekucePitanje))
                return false;

            return SvaPitanja[TekucePitanje].Contains(cist);
        }

        public void Pokreni(List<Igrac> igraci, int indeksIgre)
        {
            string putanja = NadjiFajl(Path.Combine("Data", "ko_zna_zna.txt"));
            if (putanja == null)
            {
                foreach (var ig in igraci)
                    MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "INFO|Nema podataka za Ko zna zna.");
                return;
            }

            UcitavanjePitanja(putanja);
            var pitanja = SvaPitanja.Keys.Take(5).ToList();

            foreach (var ig in igraci)
                MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"IGRA|KO_ZNA_ZNA|Broj pitanja: {pitanja.Count}");

            for (int i = 0; i < pitanja.Count; i++)
            {
                TekucePitanje = pitanja[i];
                TacanOdgovor = SvaPitanja[TekucePitanje].First();

                foreach (var ig in igraci)
                    MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"PITANJE|[{i + 1}/{pitanja.Count}] {TekucePitanje}");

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
                    if (ProveriTacanOdgovor(odgovori[ig.Id]))
                    {
                        double faktor = Math.Max(0.1, 1.0 - 0.15 * r); // -15% po mestu kašnjenja
                        double poeni = Math.Round(10.0 * faktor, 2);
                        ig.PoeniPoIgri[indeksIgre] += poeni;
                        MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"INFO|Tačno! +{poeni:0.##} poena.");
                    }
                    else
                    {
                        ig.PoeniPoIgri[indeksIgre] -= 5.0; // Fiksno -5
                        MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"INFO|Netačno! -5 poena. (Tačan odgovor: {TacanOdgovor})");
                    }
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
