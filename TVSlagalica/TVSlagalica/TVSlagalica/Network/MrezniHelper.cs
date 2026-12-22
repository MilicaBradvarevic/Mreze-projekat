using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using TVSlagalica.Models;

namespace TVSlagalica.Network
{
    public class MrezniHelper
    {
        public static void PosaljiLiniju(Socket socket, string poruka)
        {
            if (socket == null || !socket.Connected) return;
            try
            {
                byte[] podaci = Encoding.UTF8.GetBytes(poruka + "\n");
                socket.Send(podaci);
            }
            catch { }
        }

        public static List<string> ProcitajLinijePolling(Igrac igrac)
        {
            var linije = new List<string>();
            if (igrac?.TcpKlijent == null || !igrac.TcpKlijent.Connected)
                return linije;

            try
            {
                if (igrac.TcpKlijent.Poll(0, SelectMode.SelectRead))
                {
                    byte[] temp = new byte[4096];
                    int primljeno = igrac.TcpKlijent.Receive(temp);
                    if (primljeno <= 0)
                        return linije;

                    igrac.Bafer += Encoding.UTF8.GetString(temp, 0, primljeno);

                    int idx;
                    while ((idx = igrac.Bafer.IndexOf('\n')) >= 0)
                    {
                        string linija = igrac.Bafer.Substring(0, idx).Trim('\r', '\n');
                        igrac.Bafer = igrac.Bafer.Substring(idx + 1);
                        if (!string.IsNullOrWhiteSpace(linija))
                            linije.Add(linija);
                    }
                }
            }
            catch { }

            return linije;
        }
    }
}
