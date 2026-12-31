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
        bool notifyPending;
        lock (gate)
        {
            if (stopped) return;
            stopped = true;
            notifyPending = pending != null;
            if (notifyPending)
                reply = Rejected("session_closed", "编辑会话已结束或切换，请重新获取 /help。Editor session closed. Get fresh /help.");
            pending = null;
            Monitor.PulseAll(gate);
        }
        listener.Stop();
        // A queued command was definitely not started. Let the worker send the
        // rejection and close its own connection under the normal send timeout.
        if (!notifyPending) client?.Close();
    }

    internal static string Success(JToken result) =>
        new JObject { ["ok"] = true, ["result"] = result }.ToString(Newtonsoft.Json.Formatting.None);

    internal static string Rejected(string code, string reason) => Failure(code, reason, "not_started");

    internal static string Failure(string code, JToken reason, string execution = "unknown") =>
        new JObject { ["ok"] = false, ["result"] = reason, ["code"] = code, ["execution"] = execution }
            .ToString(Newtonsoft.Json.Formatting.None);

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
        catch (Exception error) { response = Failure("execution_error", error.Message); }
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
                    return Rejected("editor_timeout", "Unity 主线程 10 秒内未接收指令，未执行。可能处于暂停、后台挂起、加载或繁忙状态，请切回编辑器并确认运行正常。Unity did not pick up the command in 10s. Check pause, background suspension or loading.");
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
                        var result = HandleRequest(stream);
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

    private string HandleRequest(NetworkStream stream)
    {
        string line;
        try { line = ReadLine(stream); }
        catch (DecoderFallbackException)
        {
            return Rejected("invalid_utf8", "指令编码错误，请用 UTF-8 发送。Expected UTF-8.");
        }
        catch (IOException)
        {
            // A read timeout can leave the connection writable. A disconnected
            // peer is handled by Serve when it attempts the single response.
            return Rejected("read_failed", "接收指令超时或中断，请检查连接及末尾换行。Read timed out or interrupted. Check the connection and LF terminator.");
        }
        if (line == null)
            return Rejected("invalid_frame", "未收到完整指令或超过 1 MiB，请用换行结束。Expected one LF-terminated line up to 1 MiB.");
        if (!line.StartsWith(token + " ", StringComparison.Ordinal))
            return Rejected("invalid_session", "令牌错误或会话已更换，请从当前模组重新复制 /help。Invalid session. Get fresh /help from this mod.");
        string command = line.Substring(token.Length + 1).Trim();
        if (command.Length == 0)
            return Rejected("empty_command", "未提供指令。Missing command.");
        return Dispatch(command);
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
