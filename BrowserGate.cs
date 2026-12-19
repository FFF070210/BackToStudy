using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace ReviewDesk
{
    // Read-only loopback long poll. One small response per transition or heartbeat.
    // No browser history, URLs, commands, storage or network-wide bindings.
    internal sealed class BrowserGate : IDisposable
    {
        internal const int Port = 37261;
        const string ExtensionId = "kgakgijcginlmncelobokoajojfnegej";
        readonly object sync = new object();
        readonly Stopwatch age = Stopwatch.StartNew();
        TcpListener listener;
        int mask, clients, applied=-1;internal bool Applied{get{lock(sync) return Connected && mask!=0 && applied==mask;}}
        long lastSeen = -60000;
        bool dead;

        internal bool Connected
        {
            get { lock (sync) return listener != null && !dead && age.ElapsedMilliseconds - lastSeen < 15000; }
        }

        internal bool Start()
        {
            lock (sync)
            {
                if (dead) return false;
                if (listener != null) return true;
                TcpListener created = null;
                try
                {
                    created = new TcpListener(IPAddress.Loopback, Port);
                    created.ExclusiveAddressUse = true;
                    created.Start(12);
                    listener = created;
                    var thread = new Thread(delegate() { AcceptLoop(created); });
                    thread.IsBackground = true;
                    thread.Name = "ReviewDesk browser sync";
                    thread.Start();
                    return true;
                }
                catch
                {
                    listener = null;
                    if (created != null) try { created.Stop(); } catch { }
                    return false;
                }
            }
        }

        internal void Set(bool enabled) { Set(enabled, true, true); }

        internal void Set(bool enabled, bool douyin, bool bili)
        {
            int next = enabled ? ((douyin ? 1 : 0) | (bili ? 2 : 0)) : 0;
            lock (sync)
            {
                if (dead || next == mask) return;
                mask = next;
                Monitor.PulseAll(sync);
            }
        }

        void AcceptLoop(TcpListener server)
        {
            try
            {
                for (;;)
                {
                    TcpClient client = server.AcceptTcpClient();
                    if (Interlocked.Increment(ref clients) > 12)
                    {
                        Interlocked.Decrement(ref clients);
                        client.Close();
                        continue;
                    }
                    if (!ThreadPool.QueueUserWorkItem(Serve, client))
                    {
                        Interlocked.Decrement(ref clients);
                        client.Close();
                    }
                }
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
            finally
            {
                lock (sync)
                {
                    if (listener == server)
                    {
                        listener = null;
                        lastSeen = -60000;
                        Monitor.PulseAll(sync);
                    }
                }
                try { server.Stop(); } catch { }
            }
        }

        // A custom header forces a preflight from ordinary cross-origin pages.
        // We never accept OPTIONS, grant CORS, or change the app's mask on requests.
        static bool Parse(string header, out int previous)
        {
            previous = -2;
            string[] lines = header.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0 || lines[0] != "GET /review-gate/v1 HTTP/1.1") return false;
            bool host = false, token = false, origin = false;
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) break;
                int c = line.IndexOf(':');
                if (c <= 0 || Char.IsWhiteSpace(line[0])) return false;
                string key = line.Substring(0, c).ToLowerInvariant();
                string value = line.Substring(c + 1).Trim();
                switch (key)
                {
                    case "host":
                        if (host || value != "127.0.0.1:37261") return false;
                        host = true; break;
                    case "origin":
                        // Some Chromium builds omit Origin on an extension GET.
                        if (origin || value != "chrome-extension://" + ExtensionId) return false;
                        origin = true; break;
                    case "x-review-gate":
                        if (token || value != ExtensionId) return false;
                        token = true; break;
                    case "x-review-mask":
                        if (previous != -2) return false;
                        if (value == "-1") previous = -1;
                        else if (value.Length == 1 && value[0] >= '0' && value[0] <= '3') previous = value[0] - '0';
                        else return false;
                        break;
                    case "transfer-encoding": return false;
                    case "content-length": if (value != "0") return false; break;
                }
            }
            return host && token && previous >= -1;
        }

        static string ReadHeader(NetworkStream stream)
        {
            var bytes = new byte[8192];
            var elapsed = Stopwatch.StartNew();
            int count = 0;
            while (count < bytes.Length && elapsed.ElapsedMilliseconds < 1500)
            {
                int n = stream.Read(bytes, count, bytes.Length - count);
                if (n <= 0) break;
                int from = Math.Max(count - 3, 0);
                count += n;
                for (int i = from; i <= count - 4; i++)
                    if (bytes[i] == 13 && bytes[i+1] == 10 && bytes[i+2] == 13 && bytes[i+3] == 10)
                        return Encoding.ASCII.GetString(bytes, 0, i + 4);
            }
            return "";
        }

        void Serve(object state)
        {
            try
            {
                using (var client = (TcpClient)state)
                {
                    client.NoDelay = true;
                    client.ReceiveTimeout = 1500;
                    client.SendTimeout = 1000;
                    var stream = client.GetStream();
                    int previous;
                    bool accepted = Parse(ReadHeader(stream), out previous);
                    string body = "";
                    if (accepted)
                    {
                        lock (sync)
                        {
                            if (dead || listener == null) return;
                            lastSeen = age.ElapsedMilliseconds; applied=previous;
                            if (previous == mask) Monitor.Wait(sync, 9000);
                            int value = dead || listener == null ? 0 : mask;
                            body = "review-gate-v1:" + (char)('0' + value);
                        }
                    }
                    string response = "HTTP/1.1 " + (accepted ? "200 OK" : "403 Forbidden") +
                        "\r\nCache-Control: no-store\r\nContent-Type: text/plain; charset=us-ascii" +
                        "\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\nContent-Length: " +
                        body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\r\n\r\n" + body;
                    byte[] output = Encoding.ASCII.GetBytes(response);
                    stream.Write(output, 0, output.Length);
                }
            }
            catch (System.IO.IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
            finally { Interlocked.Decrement(ref clients); }
        }

        public void Dispose()
        {
            TcpListener stop;
            lock (sync)
            {
                if (dead) return;
                dead = true;
                mask = 0;
                stop = listener;
                listener = null;
                Monitor.PulseAll(sync);
            }
            if (stop != null) try { stop.Stop(); } catch { }
        }
    }
}

