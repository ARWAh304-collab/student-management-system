using System.Net.Sockets;
using SchoolManagementSystem.Network;

namespace SchoolManagementSystem.Client
{
    // Student / reception application. Connects to the School Management System
    // server and lets the user ask for student information, send requests and
    // receive the administrator's announcements and decisions.
    public class ClientForm : Form
    {
        private readonly StudentNetClient client = new StudentNetClient();
        private CancellationTokenSource? connectCts;
        private bool connecting;

        private readonly TextBox txtHost = new TextBox();
        private readonly NumericUpDown nudPort = new NumericUpDown();
        private readonly TextBox txtName = new TextBox();
        private readonly Button btnConnect = new Button();
        private readonly Button btnDisconnect = new Button();
        private readonly Label lblStatus = new Label();

        private readonly TextBox txtStudentId = new TextBox();
        private readonly Button btnGetStudent = new Button();
        private readonly Button btnGetAttendance = new Button();
        private readonly TextBox txtRequest = new TextBox();
        private readonly Button btnSendRequest = new Button();
        private readonly Button btnPing = new Button();

        private readonly ListBox lstMessages = new ListBox();

        public ClientForm()
        {
            BuildUi();

            client.MessageReceived += message => OnUi(() => HandleMessage(message));
            client.Disconnected += reason => OnUi(() =>
            {
                AddLine("Disconnected: " + reason);
                UpdateState();
            });

            FormClosing += (s, e) => client.Disconnect();

            UpdateState();
        }

        // ================= UI =================

        private void BuildUi()
        {
            // Scale positions together with the Windows display scaling (DPI),
            // otherwise labels overlap the text boxes on 125% / 150% screens.
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Text = "School Network Client";
            Size = new Size(900, 640);
            MinimumSize = new Size(820, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(240, 244, 250);
            Font = new Font("Segoe UI", 9.5F);

            // ----- top: connection -----
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 100, BackColor = Color.FromArgb(26, 60, 142) };

            pnlTop.Controls.Add(Lbl("Server address:", 15, 18));
            txtHost.Left = 125; txtHost.Top = 14; txtHost.Width = 140; txtHost.Text = "127.0.0.1";
            pnlTop.Controls.Add(txtHost);

            pnlTop.Controls.Add(Lbl("Port:", 285, 18));
            nudPort.Left = 325; nudPort.Top = 14; nudPort.Width = 80;
            nudPort.Minimum = 1; nudPort.Maximum = 65535; nudPort.Value = NetProtocol.DefaultPort;
            pnlTop.Controls.Add(nudPort);

            pnlTop.Controls.Add(Lbl("Client name:", 425, 18));
            txtName.Left = 515; txtName.Top = 14; txtName.Width = 140; txtName.Text = "Reception1";
            pnlTop.Controls.Add(txtName);

            StyleButton(btnConnect, "Connect", 15, 52, 120, Color.FromArgb(46, 158, 79));
            StyleButton(btnDisconnect, "Disconnect", 145, 52, 120, Color.FromArgb(192, 57, 43));
            btnConnect.Click += btnConnect_Click;
            btnDisconnect.Click += btnDisconnect_Click;
            pnlTop.Controls.Add(btnConnect);
            pnlTop.Controls.Add(btnDisconnect);

            lblStatus.Left = 285; lblStatus.Top = 58; lblStatus.AutoSize = true;
            lblStatus.ForeColor = Color.White;
            lblStatus.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            pnlTop.Controls.Add(lblStatus);

            // ----- bottom: operations -----
            var grpOps = new GroupBox { Text = "Requests to the server", Dock = DockStyle.Bottom, Height = 160 };

            grpOps.Controls.Add(Lbl("Student ID:", 15, 34, Color.Black));
            txtStudentId.Left = 100; txtStudentId.Top = 30; txtStudentId.Width = 150;
            grpOps.Controls.Add(txtStudentId);

            StyleButton(btnGetStudent, "Get student info", 265, 28, 150, Color.FromArgb(31, 58, 147));
            StyleButton(btnGetAttendance, "Get attendance", 425, 28, 150, Color.FromArgb(31, 58, 147));
            StyleButton(btnPing, "Ping", 585, 28, 80, Color.FromArgb(100, 100, 100));
            btnGetStudent.Click += async (s, e) => await GetStudentAsync("GET_STUDENT");
            btnGetAttendance.Click += async (s, e) => await GetStudentAsync("GET_ATTENDANCE");
            btnPing.Click += async (s, e) => await SendCommandAsync("PING");
            grpOps.Controls.Add(btnGetStudent);
            grpOps.Controls.Add(btnGetAttendance);
            grpOps.Controls.Add(btnPing);

            grpOps.Controls.Add(Lbl("Request text:", 15, 82, Color.Black));
            txtRequest.Left = 100; txtRequest.Top = 78; txtRequest.Width = 565;
            grpOps.Controls.Add(txtRequest);

            StyleButton(btnSendRequest, "Send request", 680, 76, 150, Color.FromArgb(46, 158, 79));
            btnSendRequest.Click += async (s, e) => await SendRequestAsync();
            grpOps.Controls.Add(btnSendRequest);

            grpOps.Controls.Add(new Label
            {
                Text = "The student ID must exist in the school database (add students in the main application).",
                Left = 15, Top = 120, AutoSize = true, ForeColor = Color.Gray
            });

            // ----- center: messages -----
            lstMessages.Dock = DockStyle.Fill;
            lstMessages.HorizontalScrollbar = true;
            lstMessages.BackColor = Color.White;
            var grpMessages = new GroupBox { Text = "Messages", Dock = DockStyle.Fill, Padding = new Padding(8) };
            grpMessages.Controls.Add(lstMessages);

            Controls.Add(grpMessages);
            Controls.Add(grpOps);
            Controls.Add(pnlTop);
        }

        private static Label Lbl(string text, int left, int top, Color? color = null) =>
            new Label { Text = text, Left = left, Top = top, AutoSize = true, ForeColor = color ?? Color.White };

        private static void StyleButton(Button b, string text, int left, int top, int width, Color color)
        {
            b.Text = text;
            b.Left = left; b.Top = top; b.Width = width; b.Height = 32;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = color;
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
        }

        // ================= thread-safe helpers =================

        // Messages arrive on a background thread; controls can only be changed on the UI thread.
        private void OnUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                if (InvokeRequired)
                    BeginInvoke(action);
                else
                    action();
            }
            catch (InvalidOperationException ex)
            {
                System.Diagnostics.Debug.WriteLine("UI update skipped: " + ex.Message);
            }
        }

        private void AddLine(string text)
        {
            lstMessages.Items.Add($"[{DateTime.Now:HH:mm:ss}] {text}");
            lstMessages.TopIndex = lstMessages.Items.Count - 1;
        }

        // Enable / disable controls according to the connection state.
        private void UpdateState()
        {
            bool isConnected = client.IsConnected;

            btnConnect.Enabled = !isConnected && !connecting;
            btnDisconnect.Enabled = isConnected || connecting;

            txtHost.Enabled = !isConnected && !connecting;
            nudPort.Enabled = !isConnected && !connecting;
            txtName.Enabled = !isConnected && !connecting;

            txtStudentId.Enabled = isConnected;
            txtRequest.Enabled = isConnected;
            btnGetStudent.Enabled = isConnected;
            btnGetAttendance.Enabled = isConnected;
            btnSendRequest.Enabled = isConnected;
            btnPing.Enabled = isConnected;

            lblStatus.Text = connecting ? "Status: Connecting..."
                           : isConnected ? $"Status: Connected to {txtHost.Text.Trim()}:{(int)nudPort.Value}"
                           : "Status: Disconnected";
        }

        // ================= connect / disconnect =================

        private async void btnConnect_Click(object? sender, EventArgs e)
        {
            if (client.IsConnected || connecting)
            {
                MessageBox.Show("The client is already connected.", "Connection",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string host = txtHost.Text.Trim();
            string name = txtName.Text.Trim();
            int port = (int)nudPort.Value;

            if (host.Length == 0)
            {
                MessageBox.Show("Please enter the server address.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (port < 1 || port > 65535)
            {
                MessageBox.Show("The port must be between 1 and 65535.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (name.Length == 0)
            {
                MessageBox.Show("Please enter a client name.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // give up after 5 seconds; Disconnect also cancels while connecting
            connectCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            connecting = true;
            UpdateState();
            AddLine($"Connecting to {host}:{port} ...");

            try
            {
                await client.ConnectAsync(host, port, name, connectCts.Token);
                AddLine("Connected.");
            }
            catch (OperationCanceledException)
            {
                AddLine("Connection cancelled or timed out.");
            }
            catch (SocketException ex)
            {
                AddLine("Connection failed: " + ex.Message);
                MessageBox.Show(
                    "Could not connect to the server.\nMake sure the server is running and the address and port are correct.\n\n" + ex.Message,
                    "Connection Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                AddLine("Connection error: " + ex.Message);
                MessageBox.Show("Connection error:\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                connecting = false;
                connectCts?.Dispose();
                connectCts = null;
                UpdateState();
            }
        }

        private void btnDisconnect_Click(object? sender, EventArgs e)
        {
            if (connecting)
            {
                connectCts?.Cancel();   // stop the connection attempt
                return;
            }

            if (!client.IsConnected)
            {
                MessageBox.Show("The client is not connected.", "Connection",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            client.Disconnect();
        }

        // ================= sending =================

        private async Task GetStudentAsync(string command)
        {
            string id = txtStudentId.Text.Trim();

            if (id.Length == 0)
            {
                MessageBox.Show("Please enter the student ID.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await SendCommandAsync($"{command}|{NetProtocol.Clean(id)}");
        }

        private async Task SendRequestAsync()
        {
            string id = txtStudentId.Text.Trim();
            string text = txtRequest.Text.Trim();

            if (id.Length == 0)
            {
                MessageBox.Show("Please enter the student ID.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (text.Length == 0)
            {
                MessageBox.Show("Please type the request text.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await SendCommandAsync($"REQUEST|{NetProtocol.Clean(id)}|{NetProtocol.Clean(text)}");
            txtRequest.Clear();
        }

        private async Task SendCommandAsync(string command)
        {
            if (!client.IsConnected)
            {
                MessageBox.Show("You are not connected to the server.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                await client.SendAsync(command);
                AddLine("Sent: " + command);
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is InvalidOperationException || ex is ObjectDisposedException)
            {
                AddLine("Could not send: " + ex.Message);
            }
        }

        // ================= receiving =================

        // Turns a server message into readable text.
        private void HandleMessage(string message)
        {
            string[] p = message.Split(NetProtocol.Separator);

            string Part(int i) => i < p.Length ? p[i] : "";

            string text = Part(0) switch
            {
                "WELCOME" => Part(1),
                "OK" => Part(1),
                "PONG" => "Server time is " + Part(1),
                "STUDENT" => $"Student {Part(1)}: {Part(2)} | Class: {Part(3)} | Gender: {Part(4)} | Phone: {Part(5)}",
                "ATTENDANCE" => $"Student {Part(1)} attendance: Present {Part(2)} day(s), Absent {Part(3)} day(s)",
                "ACK" => $"Request #{Part(1)} received. {Part(2)}",
                "REQUEST_UPDATE" => $"Request #{Part(1)} was {Part(2).ToUpperInvariant()}. Reply: {Part(3)}",
                "BROADCAST" => "ANNOUNCEMENT: " + Part(1),
                "SHUTDOWN" => "SERVER NOTICE: " + Part(1),
                "ERROR" => "Error: " + Part(1),
                _ => message
            };

            AddLine("Received: " + text);
        }
    }
}
