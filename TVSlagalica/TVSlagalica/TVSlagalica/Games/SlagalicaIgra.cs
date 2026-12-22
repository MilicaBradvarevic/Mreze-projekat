using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TVSlagalica.Models;
using TVSlagalica.Network;

namespace TVSlagalica.Games
{
    public class SlagalicaIgra
    {
        public char[] PonudjenaSlova { get; private set; }
        public string SastavljenaRec { get; private set; }

        private static readonly char[] Samoglasnici = { 'A', 'E', 'I', 'O', 'U' };
        private static readonly char[] Suglasnici = {
            'B', 'C', 'Č', 'Ć', 'D', 'Đ', 'F', 'G', 'H', 'J', 'K', 'L',
            'M', 'N', 'P', 'R', 'S', 'Š', 'T', 'V', 'Z', 'Ž'
        };
        private readonly Random _rng = new Random();

        public void GenerisiSlova()
        {
            PonudjenaSlova = new char[12];
            int brojSamoglasnika = _rng.Next(2, 5); // 2, 3 ili najviše 4 samoglasnika

            var lista = new List<char>();
            for (int i = 0; i < brojSamoglasnika; i++)
                lista.Add(Samoglasnici[_rng.Next(Samoglasnici.Length)]);

            while (lista.Count < 12)
                lista.Add(Suglasnici[_rng.Next(Suglasnici.Length)]);

            // Izmešaj slova
            for (int i = lista.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                char tmp = lista[i];
                lista[i] = lista[j];
                lista[j] = tmp;
            }

            PonudjenaSlova = lista.ToArray();
        }

        public double ProveriRec(string rec)
        {
            SastavljenaRec = (rec ?? "").Trim().ToUpper();
            if (string.IsNullOrEmpty(SastavljenaRec))
                return 0;

            var dostupno = new Dictionary<char, int>();
            foreach (char c in PonudjenaSlova)
            {
                if (!dostupno.ContainsKey(c)) dostupno[c] = 0;
                dostupno[c]++;
            }

            foreach (char c in SastavljenaRec)
            {
                if (!dostupno.ContainsKey(c) || dostupno[c] <= 0)
                    return 0; // Nevažeće slovo ili previše ponavljanja
                dostupno[c]--;
            }

            return 2 * SastavljenaRec.Length;
        }

        public void Pokreni(List<Igrac> igraci, int indeksIgre)
        {
            GenerisiSlova();
            string slovaTekst = string.Join(" ", PonudjenaSlova);

            foreach (var ig in igraci)
            {
                MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "IGRA|SLAGALICA|Sastavi najdužu reč od ponuđenih 12 slova:");
                MrezniHelper.PosaljiLiniju(ig.TcpKlijent, $"STAVKA|SLOVA|{slovaTekst}");
                MrezniHelper.PosaljiLiniju(ig.TcpKlijent, "PITANJE|Unesi svoju reč:");
            }

            var odgovori = new Dictionary<int, string>();
            var poeni = new Dictionary<int, double>();

            // Polling dok svi igrači ne pošalju reč
            while (odgovori.Count < igraci.Count)
            {
                foreach (var ig in igraci)
                {
                    if (odgovori.ContainsKey(ig.Id)) continue;
                    var linije = MrezniHelper.ProcitajLinijePolling(ig);
                    if (linije.Count > 0)
                    {
                        string rec = linije[0];
                        odgovori[ig.Id] = rec;
                        double p = ProveriRec(rec);
                        poeni[ig.Id] = p;
                    }
                }
                Thread.Sleep(50);
            }

            // Bonus +5 za najdužu validnu reč (ako ima bar 2 igrača i postoji validna reč)
            double maxPoena = poeni.Values.Max();
            if (maxPoena > 0 && igraci.Count > 1)
            {
                var pobednici = poeni.Where(kv => kv.Value == maxPoena).Select(kv => kv.Key).ToList();
                if (pobednici.Count == 1)
                {
                    poeni[pobednici[0]] += 5;
                    var pob = igraci.First(i => i.Id == pobednici[0]);
                    MrezniHelper.PosaljiLiniju(pob.TcpKlijent, "INFO|Tvoja reč je najduža! +5 bonus poena!");
                }
            }

            foreach (var ig in igraci)
            {
                double dobijeno = poeni[ig.Id];
                ig.PoeniPoIgri[indeksIgre] = dobijeno;
                MrezniHelper.PosaljiLiniju(ig.TcpKlijent,
                    dobijeno > 0
                        ? $"INFO|Reč '{odgovori[ig.Id]}' prihvaćena! Osvojeno: {dobijeno:0.##} poena."
                        : $"INFO|Reč '{odgovori[ig.Id]}' nije validna. 0 poena.");
            }
        }
    }
}
