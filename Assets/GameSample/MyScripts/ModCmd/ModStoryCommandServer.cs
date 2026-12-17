using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;

// One connection = one command. Only the Unity thread, in Pump, touches the editor.
// The worker owns at most one pending request; a stalled editor cannot grow a queue.
internal sealed class ModStoryCommandServer : IDisposable
{
    private const int MaxBytes = 1024 * 1024;
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
    private readonly object gate = new object();
    private readonly string token = Guid.NewGuid().ToString("N");
    private TcpClient client;
    private volatile bool stopped;
    private volatile string pending;
    private string reply;

    internal int Port { get; private set; }
    internal string Token => token;
    internal bool HasRequest => pending != null;
    internal bool Running => !stopped;

    internal void Start()
    {
        listener.Start(4);
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        new Thread(Serve) { IsBackground = true, Name = "ModStory Cmd" }.Start();
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (stopped) return;
            stopped = true;
            pending = null;
            Monitor.PulseAll(gate);
        }
        listener.Stop();
        client?.Close();
    }

    internal static string Reply(bool ok, JToken result) =>
        new JObject { ["ok"] = ok, ["result"] = result }.ToString(Newtonsoft.Json.Formatting.None);

    internal void Pump(Func<string, string> execute)
    {
        string command;
        lock (gate)
        {
            if (stopped || pending == null) return;
            command = pending;
            pending = null;
        }
        string response;
        try { response = execute(command); }
        catch (Exception error) { response = Reply(false, error.Message); }
        lock (gate)
        {
            reply = response;
            Monitor.PulseAll(gate);
        }
    }

    private string Dispatch(string command)
    {
        lock (gate)
        {
            if (stopped) return null;
            reply = null;
            pending = command;
            while (!stopped && reply == null)
            {
                // Cancel a request that has not started. Once claimed, wait for its actual result.
                if (!Monitor.Wait(gate, 10000) && pending != null)
                {
                    pending = null;
                    return Reply(false, "ModStory not responding; command not executed.");
                }
            }
            return reply;
        }
    }

    private void Serve()
    {
        try
        {
            while (!stopped)
            {
                using (var connection = listener.AcceptTcpClient())
                {
                    lock (gate)
                    {
                        if (stopped) return;
                        client = connection;
                    }
                    try
                    {
                        connection.ReceiveTimeout = 3000;
                        connection.SendTimeout = 5000;
                        var stream = connection.GetStream();
                        var line = ReadLine(stream);
                        string result;
                        if (line == null) result = Reply(false, "Expected one UTF-8 line, max 1 MiB.");
                        else if (!line.StartsWith(token + " ", StringComparison.Ordinal))
                            result = Reply(false, "Invalid ModStory session.");
                        else result = Dispatch(line.Substring(token.Length + 1).Trim());

                        if (result == null) return;
                        var bytes = Utf8.GetBytes(result + "\n");
                        stream.Write(bytes, 0, bytes.Length);
                    }
                    catch (Exception e) when (e is IOException || e is SocketException ||
                        e is ObjectDisposedException || e is ArgumentException || e is InvalidOperationException)
                    {
                        // Malformed input or disconnected peer: keep accepting other requests.
                    }
                    finally { lock (gate) client = null; }
                }
            }
        }
        catch (Exception) when (stopped) { }
        catch (SocketException) { }
        finally { Dispose(); }
    }

    private static string ReadLine(NetworkStream stream)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        var buffer = new byte[4096];
        using (var line = new MemoryStream())
        {
            while (elapsed.ElapsedMilliseconds < 5000)
            {
                int read = stream.Read(buffer, 0, buffer.Length);
                if (read == 0) break;
                int end = Array.IndexOf(buffer, (byte)'\n', 0, read);
                int count = end < 0 ? read : end;
                if (line.Length + count > MaxBytes) break;
                line.Write(buffer, 0, count);
                if (end >= 0) return Utf8.GetString(line.GetBuffer(), 0, (int)line.Length);
            }
        }
        return null;
    }
}
