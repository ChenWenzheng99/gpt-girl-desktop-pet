using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class MailPacket
{
    public string type { get; set; }
    public string session { get; set; }
    public int id { get; set; }
    public string source { get; set; }
    public string token { get; set; }
    public string url { get; set; }
}

internal sealed class PetMailConnection : IDisposable
{
    private const int MaxFrame = 4096;
    private const string AddonId = "gpt-girl-mail@chenwenzheng99.github.io";
    private const string TaskOrigin = "chrome-extension://eponaffgkanplcaiokgcpfpcimeonjja/";

    internal static bool IsTaskHostLaunch(string[] arguments)
    {
        return arguments.Length > 0 && arguments[0] == TaskOrigin;
    }

    internal static bool IsNativeHostLaunch(string[] arguments)
    {
        return (arguments.Length == 1 && arguments[0] == "--mail-host") ||
            (arguments.Length == 2 && arguments[1] == AddonId &&
                string.Equals(Path.GetFileName(arguments[0]), "com.gptgirl.mail.json", StringComparison.OrdinalIgnoreCase));
    }

    private readonly object gate = new object();
    private readonly object writeGate = new object();
    private readonly Action<MailPacket> receive;
    private readonly bool taskChannel;
    private NamedPipeServerStream current;
    private bool disposed;

    internal PetMailConnection(Action<MailPacket> receive, bool taskChannel = false)
    {
        this.receive = receive;
        this.taskChannel = taskChannel;
        Task.Factory.StartNew(Listen, TaskCreationOptions.LongRunning);
    }

    private static string PipeName(bool taskChannel)
    {
        return (taskChannel ? "GptGirl.ChatTasks." : "GptGirl.Mail.") + WindowsIdentity.GetCurrent().User.Value;
    }

    private void Listen()
    {
        var permission = new PipeSecurity();
        permission.SetAccessRuleProtection(true, false);
        permission.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        while (true)
        {
            lock (gate) if (disposed) return;
            try
            {
                using (var pipe = new NamedPipeServerStream(PipeName(taskChannel), PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous, MaxFrame, MaxFrame, permission))
                {
                    lock (gate)
                    {
                        if (disposed) return;
                        current = pipe;
                    }
                    pipe.WaitForConnection();
                    var json = new JavaScriptSerializer { MaxJsonLength = MaxFrame, RecursionLimit = 4 };
                    byte[] frame;
                    while ((frame = ReadFrame(pipe)) != null)
                    {
                        MailPacket packet;
                        try { packet = json.Deserialize<MailPacket>(Encoding.UTF8.GetString(frame)); }
                        catch (ArgumentException) { continue; }
                        catch (InvalidOperationException) { continue; }
                        if (packet != null) receive(packet);
                    }
                }
            }
            catch (IOException) { Thread.Sleep(150); }
            catch (ObjectDisposedException) { }
            finally
            {
                lock (gate) current = null;
                receive(null);
            }
        }
    }

    internal void Send(MailPacket packet)
    {
        NamedPipeServerStream pipe;
        lock (gate) pipe = current;
        if (pipe == null) return;
        var data = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(packet));
        Task.Run(() =>
        {
            lock (writeGate)
            {
                try { if (pipe.IsConnected) WriteFrame(pipe, data); }
                catch (IOException) { }
                catch (ObjectDisposedException) { }
            }
        });
    }

    internal static int RunNativeHost(bool taskChannel = false)
    {
        try
        {
            using (var pipe = new NamedPipeClientStream(".", PipeName(taskChannel), PipeDirection.InOut, PipeOptions.Asynchronous))
            {
                pipe.Connect(1100);
                var input = Console.OpenStandardInput();
                var output = Console.OpenStandardOutput();
                var incoming = Task.Factory.StartNew(() => CopyFrames(input, pipe), TaskCreationOptions.LongRunning);
                var outgoing = Task.Factory.StartNew(() => CopyFrames(pipe, output), TaskCreationOptions.LongRunning);
                Task.WaitAny(incoming, outgoing);
            }
        }
        catch (IOException) { }
        catch (TimeoutException) { }
        return 0;
    }

    private static void CopyFrames(Stream source, Stream destination)
    {
        byte[] frame;
        while ((frame = ReadFrame(source)) != null)
            WriteFrame(destination, frame);
    }

    private static byte[] ReadFrame(Stream stream)
    {
        int first = stream.ReadByte();
        if (first < 0) return null;
        byte[] header = new byte[4];
        header[0] = (byte)first;
        ReadRemaining(stream, header, 1);
        int size = BitConverter.ToInt32(header, 0);
        if (size < 1 || size > MaxFrame) throw new InvalidDataException("Invalid native message length.");
        byte[] data = new byte[size];
        ReadRemaining(stream, data, 0);
        return data;
    }

    private static void ReadRemaining(Stream stream, byte[] data, int offset)
    {
        while (offset < data.Length)
        {
            int count = stream.Read(data, offset, data.Length - offset);
            if (count == 0) throw new EndOfStreamException();
            offset += count;
        }
    }

    private static void WriteFrame(Stream stream, byte[] data)
    {
        byte[] header = BitConverter.GetBytes(data.Length);
        stream.Write(header, 0, header.Length);
        stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            if (current != null) current.Dispose();
        }
    }
}
