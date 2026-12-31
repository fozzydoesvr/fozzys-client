using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;

namespace FozzysModChecker
{
    public static class Wire
    {
        static void Put(MemoryStream m, string s)
        {
            var b = Encoding.UTF8.GetBytes(s);
            m.WriteByte((byte)(b.Length >> 8)); m.WriteByte((byte)b.Length); m.Write(b, 0, b.Length);
        }

        public static byte[] Pack(byte head, byte[] body)
        {
            var m = new MemoryStream();
            m.WriteByte(head);
            int n = body.Length;
            do { int d = n % 128; n /= 128; m.WriteByte((byte)(n > 0 ? d | 128 : d)); } while (n > 0);
            m.Write(body, 0, body.Length);
            return m.ToArray();
        }

        public static byte[] Hello(string id, string leave, int seconds)
        {
            var m = new MemoryStream();
            Put(m, "MQTT"); m.WriteByte(4); m.WriteByte(0x26); m.WriteByte((byte)(seconds >> 8)); m.WriteByte((byte)seconds);
            Put(m, id); Put(m, leave); Put(m, "");
            return Pack(0x10, m.ToArray());
        }

        public static byte[] Listen(string topic)
        {
            var m = new MemoryStream();
            m.WriteByte(0); m.WriteByte(1); Put(m, topic); m.WriteByte(0);
            return Pack(0x82, m.ToArray());
        }

        public static byte[] Say(string topic, string text)
        {
            var m = new MemoryStream();
            Put(m, topic);
            var b = Encoding.ASCII.GetBytes(text);
            m.Write(b, 0, b.Length);
            return Pack(0x31, m.ToArray());
        }

        public static byte[] Ping { get { return new byte[] { 0xC0, 0 }; } }
        public static byte[] Bye { get { return new byte[] { 0xE0, 0 }; } }

        public static bool Read(Stream s, out int head, out byte[] body)
        {
            body = null; head = s.ReadByte();
            if (head < 0) return false;
            int size = 0, shift = 0, d;
            do
            {
                d = s.ReadByte();
                if (d < 0 || shift > 21) return false;
                size |= (d & 127) << shift; shift += 7;
            } while ((d & 128) != 0);
            if (size > 4096) return false;
            body = new byte[size];
            for (int at = 0; at < size;)
            {
                int n = s.Read(body, at, size - at);
                if (n <= 0) return false;
                at += n;
            }
            return true;
        }

        public static bool Heard(int head, byte[] body, string start, out string id, out bool here)
        {
            id = null; here = false;
            if ((head & 0xF6) != 0x30 || body.Length < 2) return false;
            int n = body[0] << 8 | body[1];
            if (n != start.Length + 32 || body.Length < 2 + n || body.Length > 3 + n) return false;
            string topic = Encoding.ASCII.GetString(body, 2, n);
            if (!topic.StartsWith(start, StringComparison.Ordinal)) return false;
            id = topic.Substring(start.Length);
            foreach (char c in id) if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')) return false;
            here = body.Length == 3 + n;
            return true;
        }
    }

    public sealed class Crowd
    {
        public const double Gone = 1500;
        const int Most = 100000;
        readonly Dictionary<string, double> seen = new Dictionary<string, double>();

        public void Hear(string id, bool here, double now)
        {
            if (!here) seen.Remove(id);
            else if (seen.Count < Most || seen.ContainsKey(id)) seen[id] = now;
        }

        public int Count(double now)
        {
            List<string> old = null;
            foreach (var p in seen) if (now - p.Value > Gone) (old ?? (old = new List<string>())).Add(p.Key);
            if (old != null) foreach (var id in old) seen.Remove(id);
            return seen.Count;
        }
    }

    public sealed class Counter
    {
        const string Host = "broker.hivemq.com", Start = "fozzysmodchecker/online/v1/";
        const int Port = 8883, PingEvery = 30, HereEvery = 600, Settle = 3;
        readonly string me = Guid.NewGuid().ToString("N");
        readonly object gate = new object();
        volatile int people = -1;
        volatile bool wanted, started;
        volatile string problem = "";
        Stream pipe;
        TcpClient socket;
        string told = "";
#if SELFTEST
        public string Problem { get { return problem; } }
        public string Me { get { return me; } }
#endif

        public int People { get { return people; } }
        public string Line { get { return !Plugin.UserCounter.Value ? "" : people < 0 ? "Counting people..." : CounterText.Line(people); } }
        public string Short { get { return !Plugin.UserCounter.Value ? "Off" : people < 0 ? "Connecting" : CounterText.Short(people); } }

        static double Now { get { return System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency; } }

        public void Tick()
        {
            bool want = Plugin.UserCounter.Value;
            if (want != wanted)
            {
                wanted = want;
                if (!want) ThreadPool.QueueUserWorkItem(_ => Leave());
            }
            if (want && !started)
            {
                started = true;
                new Thread(Run) { IsBackground = true, Name = "FozzyCounter" }.Start();
            }
            string now = problem;
            if (now != told) { told = now; if (now.Length > 0) Plugin.Log.LogInfo("Online counter: " + now); }
        }

        public void Leave()
        {
            wanted = false;
            try { Send(Wire.Say(Start + me, "")); Send(Wire.Bye); } catch (Exception) { }
            Close();
        }

        void Send(byte[] b)
        {
            lock (gate)
            {
                if (pipe == null) return;
                pipe.Write(b, 0, b.Length); pipe.Flush();
            }
        }

        void Close()
        {
            var s = socket; socket = null;
            if (s != null) s.Close();
            people = -1;
        }

        void Run()
        {
            var dice = new Random(me.GetHashCode());
            int wait = 5;
            while (true)
            {
                if (!wanted) { Thread.Sleep(1000); continue; }
                double began = Now;
                try { Visit(); }
                catch (Exception e) { if (wanted) problem = "no connection, trying again (" + e.GetBaseException().GetType().Name + ")"; }
                lock (gate) pipe = null;
                Close();
                wait = Now - began > 120 ? 5 : Math.Min(wait * 2, 300);
                for (int i = 0; i < wait + dice.Next(5) && wanted; i++) Thread.Sleep(1000);
            }
        }

        void Visit()
        {
            var s = new TcpClient { NoDelay = true, SendTimeout = 10000, ReceiveTimeout = PingEvery * 3000 };
            socket = s;
            if (!s.ConnectAsync(Host, Port).Wait(10000)) throw new TimeoutException();
            using (var tls = new SslStream(s.GetStream()))
            {
                tls.AuthenticateAsClient(Host, null, SslProtocols.Tls12, false);
                lock (gate) pipe = tls;
                Send(Wire.Hello("fozzy" + me.Substring(0, 16), Start + me, PingEvery * 2));
                int head; byte[] body;
                if (!Wire.Read(tls, out head, out body) || head != 0x20 || body.Length != 2 || body[1] != 0) throw new IOException();
                Send(Wire.Listen(Start + "+"));
                Send(Wire.Say(Start + me, "1"));
                var crowd = new Crowd();
                double ready = Now + Settle, nextHere = Now + HereEvery;
                crowd.Hear(me, true, Now);
                using (new Timer(_ =>
                {
                    try
                    {
                        Send(Wire.Ping);
                        if (Now < nextHere) return;
                        nextHere = Now + HereEvery;
                        Send(Wire.Say(Start + me, "1"));
                    }
                    catch (Exception) { s.Close(); }
                }, null, Settle * 1000, PingEvery * 1000))
                    while (wanted && Wire.Read(tls, out head, out body))
                    {
                        string id; bool here;
                        if (Wire.Heard(head, body, Start, out id, out here)) crowd.Hear(id, here || id == me, Now);
                        if (Now < ready) continue;
                        crowd.Hear(me, true, Now);
                        people = crowd.Count(Now);
                        problem = "connected";
                    }
            }
        }
    }
}
