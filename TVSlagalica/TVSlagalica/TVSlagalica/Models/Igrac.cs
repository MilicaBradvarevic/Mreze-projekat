using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace TVSlagalica.Models
{
    public class Igrac
    {
        public int Id { get; set; }
        public string Ime { get; set; }
        public double[] PoeniPoIgri { get; set; }
        public List<string> IzabraneIgre { get; set; } = new List<string>();

        public Socket TcpKlijent { get; set; }
        public bool Spreman { get; set; }
        public string Bafer { get; set; } = "";

        public double UkupnoPoena
        {
            get
            {
                double suma = 0;
                if (PoeniPoIgri != null)
                {
                    foreach (var p in PoeniPoIgri)
                        suma += p;
                }
                return suma;
            }
        }

        public double PoeniSlagalica
        {
            get
            {
                double suma = 0;
                for (int i = 0; i < IzabraneIgre.Count && PoeniPoIgri != null && i < PoeniPoIgri.Length; i++)
                {
                    if (IzabraneIgre[i] == "sl")
                        suma += PoeniPoIgri[i];
                }
                return suma;
            }
        }

        public Igrac(int id, string ime, List<string> izabraneIgre)
        {
            Id = id;
            Ime = ime;
            IzabraneIgre = izabraneIgre;
            PoeniPoIgri = new double[izabraneIgre.Count];
        }
    }
}
