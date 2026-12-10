using System.Net.Sockets;
using SchoolManagementSystem.Network;

namespace SchoolManagementSystem.Client
{
    // TCP client: connects to the server, sends commands and keeps a background
    // receive loop running so incoming messages never block the GUI.
    public sealed class StudentNetClient
    {
        private TcpClient? tcp;
        private NetworkStream? stream;
        private CancellationTokenSource? cts;
        private volatile bool connected;

        // Only one send at a time on the stream.
        private readonly SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);

        // Raised from a background thread - the form marshals them to the UI thread.
        public event Action<string>? MessageReceived;
        public event Action<string>? Disconnected;

        public bool IsConnected => connected;

        public async Task ConnectAsync(
            string host, int port, string clientName, CancellationToken connectToken)
        {
            if (connected)
                throw new InvalidOperationException("The client is already connected.");

            var newTcp = new TcpClient();

            try
            {
                await newTcp.ConnectAsync(host, port, connectToken);
            }
            catch
            {
                newTcp.Dispose();
                throw;
            }

            NetworkStream newStream = newTcp.GetStream();
            var newCts = new CancellationTokenSource();

            tcp = newTcp;
            stream = newStream;
            cts = newCts;
            connected = true;

            // Continuous receive loop (runs until disconnect).
            _ = Task.Run(() => ReceiveLoopAsync(newTcp, newStream, newCts));

            await SendAsync("HELLO|" + NetProtocol.Clean(clientName));
        }

        public async Task SendAsync(string message)
        {
            NetworkStream? currentStream = stream;

            if (!connected || currentStream == null)
                throw new InvalidOperationException("Not connected to the server.");

            await writeLock.WaitAsync();

            try
            {
                await NetProtocol.SendAsync(currentStream, message, CancellationToken.None);
            }
            finally
            {
                writeLock.Release();
            }
        }

        // User pressed Disconnect: stop the receive loop and close the socket.
        public void Disconnect()
        {
            connected = false;

            try
            {
                cts?.Cancel();
            }
            catch (ObjectDisposedException ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }

            CloseSocket(tcp, stream);
        }

        private async Task ReceiveLoopAsync(
            TcpClient myTcp, NetworkStream myStream, CancellationTokenSource myCts)
        {
            string reason = "Disconnected.";

            try
            {
                while (!myCts.Token.IsCancellationRequested)
                {
                    string? message = await NetProtocol.ReceiveAsync(myStream, myCts.Token);

                    if (message == null)
                    {
                        reason = "The server closed the connection.";
                        break;
                    }

                    MessageReceived?.Invoke(message);
                }
            }
            catch (OperationCanceledException)
            {
                reason = "You disconnected from the server.";
            }
            catch (IOException ex)
            {
                reason = "Connection lost: " + ex.Message;
            }
            catch (SocketException ex)
            {
                reason = "Network error: " + ex.Message;
            }
            catch (ObjectDisposedException)
            {
                reason = "The connection was closed.";
            }
            catch (Exception ex)
            {
                reason = "Unexpected error: " + ex.Message;
            }
            finally
            {
                // Only reset the shared fields if they still belong to THIS connection
                // (the user may already have reconnected).
                if (ReferenceEquals(tcp, myTcp))
                {
                    connected = false;
                    tcp = null;
                    stream = null;
                    cts = null;
                }

                CloseSocket(myTcp, myStream);
                myCts.Dispose();

                Disconnected?.Invoke(reason);
            }
        }

        private static void CloseSocket(TcpClient? client, NetworkStream? netStream)
        {
            try
            {
                netStream?.Close();
                client?.Close();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Close error: " + ex.Message);
            }
        }
    }
}
