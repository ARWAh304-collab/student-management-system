using System.Net;
using System.Net.Sockets;

namespace SchoolManagementSystem.Network
{
    // One connected TCP client as seen by the server.
    public sealed class ConnectedClient
    {
        public int Id { get; init; }
        public TcpClient Tcp { get; init; } = null!;
        public NetworkStream Stream { get; init; } = null!;
        public string Endpoint { get; init; } = "";
        public string Name { get; set; } = "";

        // Only one task may write to this client's stream at a time, otherwise two
        // messages (reply + broadcast) could be mixed together and corrupt the stream.
        public SemaphoreSlim WriteLock { get; } = new SemaphoreSlim(1, 1);

        public string DisplayName => string.IsNullOrEmpty(Name) ? Endpoint : $"{Name} ({Endpoint})";
    }

    // The TCP server of the School Management System.
    // Clients (student/reception applications) send requests, the server answers
    // them from the database and the administrator can broadcast announcements.
    public sealed class StudentNetServer
    {
        private TcpListener? listener;
        private CancellationTokenSource? cts;
        private Task? acceptTask;

        // Shared collection: accessed by the accept loop, every client task and the UI.
        // ALWAYS protected by clientsLock.
        private readonly List<ConnectedClient> clients = new List<ConnectedClient>();
        private readonly object clientsLock = new object();
        private int nextClientId = 0;

        // These events are raised from background threads; the form marshals them to the UI.
        public event Action<string>? Log;
        public event Action? ClientsChanged;
        public event Action<int>? RequestReceived;

        public bool IsRunning => listener != null;

        public void Start(int port)
        {
            if (IsRunning)
                throw new InvalidOperationException("The server is already running.");

            // Throws SocketException if the port is already in use.
            var newListener = new TcpListener(IPAddress.Any, port);
            newListener.Start();

            listener = newListener;
            cts = new CancellationTokenSource();

            CancellationToken token = cts.Token;
            acceptTask = Task.Run(() => AcceptLoopAsync(newListener, token));

            Log?.Invoke($"Server started. Listening on port {port}.");
        }

        // Stops the server: tells the clients, then closes everything.
        public async Task StopAsync()
        {
            if (!IsRunning)
                return;

            List<ConnectedClient> snapshot = GetClients();

            foreach (ConnectedClient client in snapshot)
                await SendSafeAsync(client, "SHUTDOWN|The server is stopping.");

            Stop();
        }

        // Synchronous stop (also used when the window is closing).
        public void Stop()
        {
            if (!IsRunning)
                return;

            try
            {
                cts?.Cancel();
                listener?.Stop();
            }
            catch (Exception ex)
            {
                Log?.Invoke("Error while stopping the listener: " + ex.Message);
            }
            finally
            {
                listener = null;
            }

            List<ConnectedClient> snapshot;

            lock (clientsLock)
            {
                snapshot = new List<ConnectedClient>(clients);
                clients.Clear();
            }

            foreach (ConnectedClient client in snapshot)
                CloseClient(client);

            cts?.Dispose();
            cts = null;

            ClientsChanged?.Invoke();
            Log?.Invoke("Server stopped.");
        }

        // Copy of the connected clients so callers can loop without holding the lock.
        public List<ConnectedClient> GetClients()
        {
            lock (clientsLock)
            {
                return new List<ConnectedClient>(clients);
            }
        }

        // ---------- Accepting clients ----------

        private async Task AcceptLoopAsync(TcpListener tcpListener, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    TcpClient tcp = await tcpListener.AcceptTcpClientAsync(token);

                    var client = new ConnectedClient
                    {
                        Id = Interlocked.Increment(ref nextClientId),
                        Tcp = tcp,
                        Stream = tcp.GetStream(),
                        Endpoint = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown"
                    };

                    lock (clientsLock)
                    {
                        clients.Add(client);
                    }

                    Log?.Invoke($"Client connected: {client.Endpoint}");
                    ClientsChanged?.Invoke();

                    // Every client gets its own independent task.
                    _ = Task.Run(() => HandleClientAsync(client, token));
                }
            }
            catch (OperationCanceledException)
            {
                Log?.Invoke("Stopped accepting new connections.");
            }
            catch (ObjectDisposedException)
            {
                Log?.Invoke("Listener closed.");
            }
            catch (SocketException ex)
            {
                Log?.Invoke("Network error while accepting clients: " + ex.Message);
            }
            catch (Exception ex)
            {
                Log?.Invoke("Unexpected error in accept loop: " + ex.Message);
            }
        }

        // ---------- Talking to one client (continuous receive loop) ----------

        private async Task HandleClientAsync(ConnectedClient client, CancellationToken token)
        {
            try
            {
                await SendAsync(client, "WELCOME|Connected to the School Management System server.");

                while (!token.IsCancellationRequested)
                {
                    string? message = await NetProtocol.ReceiveAsync(client.Stream, token);

                    if (message == null)
                        break; // the client closed the connection

                    Log?.Invoke($"Received from {client.DisplayName}: {message}");

                    string? reply = await ProcessMessageAsync(client, message);

                    if (reply != null)
                        await SendAsync(client, reply);
                }
            }
            catch (OperationCanceledException)
            {
                Log?.Invoke($"Connection with {client.DisplayName} cancelled.");
            }
            catch (IOException ex)
            {
                Log?.Invoke($"Connection lost with {client.DisplayName}: {ex.Message}");
            }
            catch (SocketException ex)
            {
                Log?.Invoke($"Network error with {client.DisplayName}: {ex.Message}");
            }
            catch (ObjectDisposedException)
            {
                Log?.Invoke($"Connection with {client.DisplayName} was closed.");
            }
            catch (Exception ex)
            {
                Log?.Invoke($"Error with {client.DisplayName}: {ex.Message}");
            }
            finally
            {
                RemoveClient(client);
            }
        }

        // Runs the command and returns the reply text (or null for no reply).
        private async Task<string?> ProcessMessageAsync(ConnectedClient client, string message)
        {
            string[] parts = message.Split(NetProtocol.Separator, 3);
            string command = parts[0].Trim().ToUpperInvariant();

            try
            {
                switch (command)
                {
                    case "HELLO":
                    {
                        string name = NetProtocol.Clean(parts.Length > 1 ? parts[1] : "");

                        if (name.Length == 0)
                            return "ERROR|Client name is required.";

                        client.Name = name.Length > 30 ? name.Substring(0, 30) : name;
                        ClientsChanged?.Invoke();
                        return $"OK|Hello {client.Name}, you are registered.";
                    }

                    case "PING":
                        return "PONG|" + DateTime.Now.ToString("HH:mm:ss");

                    case "GET_STUDENT":
                    {
                        string id = parts.Length > 1 ? parts[1].Trim() : "";

                        if (id.Length == 0)
                            return "ERROR|Student ID is required.";

                        StudentInfo? s = await Task.Run(() => StudentData.GetById(id));

                        if (s == null)
                            return "ERROR|Student not found: " + NetProtocol.Clean(id);

                        return string.Join(NetProtocol.Separator, "STUDENT",
                            NetProtocol.Clean(s.ID), NetProtocol.Clean(s.Name),
                            NetProtocol.Clean(s.Class), NetProtocol.Clean(s.Gender),
                            NetProtocol.Clean(s.Phone));
                    }

                    case "GET_ATTENDANCE":
                    {
                        string id = parts.Length > 1 ? parts[1].Trim() : "";

                        if (id.Length == 0)
                            return "ERROR|Student ID is required.";

                        bool exists = await Task.Run(() => StudentData.Exists(id));

                        if (!exists)
                            return "ERROR|Student not found: " + NetProtocol.Clean(id);

                        var summary = await Task.Run(() => AttendanceData.GetStudentSummary(id));
                        return $"ATTENDANCE|{NetProtocol.Clean(id)}|{summary.Present}|{summary.Absent}";
                    }

                    case "REQUEST":
                    {
                        string id = parts.Length > 1 ? parts[1].Trim() : "";
                        string text = NetProtocol.Clean(parts.Length > 2 ? parts[2] : "");

                        if (id.Length == 0 || text.Length == 0)
                            return "ERROR|Student ID and request text are required.";

                        bool exists = await Task.Run(() => StudentData.Exists(id));

                        if (!exists)
                            return "ERROR|Student not found: " + NetProtocol.Clean(id);

                        string clientName = string.IsNullOrEmpty(client.Name) ? client.Endpoint : client.Name;
                        int requestId = await Task.Run(() => RequestData.Add(id, clientName, text));

                        RequestReceived?.Invoke(requestId);
                        return $"ACK|{requestId}|Your request was received and is pending.";
                    }

                    default:
                        return "ERROR|Unknown command: " + NetProtocol.Clean(command);
                }
            }
            catch (Exception ex)
            {
                // Database problems must not kill the connection.
                Log?.Invoke("Error while processing a request: " + ex.Message);
                return "ERROR|The server could not process your request.";
            }
        }

        // ---------- Sending ----------

        private async Task SendAsync(ConnectedClient client, string message)
        {
            await client.WriteLock.WaitAsync();

            try
            {
                await NetProtocol.SendAsync(client.Stream, message, CancellationToken.None);
            }
            finally
            {
                client.WriteLock.Release();
            }
        }

        // Send that never throws (used for broadcast / notices).
        private async Task SendSafeAsync(ConnectedClient client, string message)
        {
            try
            {
                await SendAsync(client, message);
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
            {
                Log?.Invoke($"Could not send to {client.DisplayName}: {ex.Message}");
            }
        }

        // Sends an announcement to every connected client.
        public async Task<int> BroadcastAsync(string text)
        {
            List<ConnectedClient> snapshot = GetClients();
            string message = "BROADCAST|" + NetProtocol.Clean(text);

            await Task.WhenAll(snapshot.Select(c => SendSafeAsync(c, message)));

            Log?.Invoke($"Broadcast sent to {snapshot.Count} client(s): {text}");
            return snapshot.Count;
        }

        // Tells the client that sent a request what the administrator decided.
        public async Task NotifyRequestUpdateAsync(int requestId, string status, string reply)
        {
            string? clientName = await Task.Run(() => RequestData.GetClientName(requestId));

            List<ConnectedClient> targets = GetClients()
                .Where(c => c.Name == clientName || c.Endpoint == clientName)
                .ToList();

            if (targets.Count == 0)
            {
                Log?.Invoke($"Request #{requestId} updated; the client is offline (saved in the database).");
                return;
            }

            string message = $"REQUEST_UPDATE|{requestId}|{status}|{NetProtocol.Clean(reply)}";

            foreach (ConnectedClient target in targets)
                await SendSafeAsync(target, message);

            Log?.Invoke($"Request #{requestId} update sent to {clientName}.");
        }

        // ---------- Removing / closing clients ----------

        private void RemoveClient(ConnectedClient client)
        {
            bool removed;

            lock (clientsLock)
            {
                removed = clients.Remove(client);
            }

            CloseClient(client);

            if (removed)
            {
                Log?.Invoke($"Client disconnected: {client.DisplayName}");
                ClientsChanged?.Invoke();
            }
        }

        private void CloseClient(ConnectedClient client)
        {
            try
            {
                client.Stream.Close();
                client.Tcp.Close();
            }
            catch (Exception ex)
            {
                Log?.Invoke($"Error while closing {client.Endpoint}: {ex.Message}");
            }
        }
    }
}
