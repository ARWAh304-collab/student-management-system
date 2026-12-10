using System.Data;
using System.Net.Sockets;
using SchoolManagementSystem.Network;

namespace SchoolManagementSystem
{
    // Administrator window of the TCP server.
    // Clients connect to it, ask for student information, send requests and receive
    // announcements. The administrator can approve / reject the requests.
    public class ServerForm : Form
    {
        private readonly StudentNetServer server = new StudentNetServer();
        private readonly SplitContainer split = new SplitContainer();

        private readonly NumericUpDown nudPort = new NumericUpDown();
        private readonly Button btnStart = new Button();
        private readonly Button btnStop = new Button();
        private readonly Label lblStatus = new Label();

        private readonly Label lblClients = new Label();
        private readonly ListBox lstClients = new ListBox();

        private readonly TextBox txtLog = new TextBox();

        private readonly DataGridView dgvRequests = new DataGridView();
        private readonly TextBox txtReply = new TextBox();
        private readonly Button btnApprove = new Button();
        private readonly Button btnReject = new Button();
        private readonly Button btnRefresh = new Button();

        private readonly TextBox txtBroadcast = new TextBox();
        private readonly Button btnBroadcast = new Button();

        public ServerForm()
        {
            BuildUi();

            // The server raises these events from background threads.
            server.Log += message => OnUi(() => AppendLog(message));
            server.ClientsChanged += () => OnUi(RefreshClients);
            server.RequestReceived += id => OnUi(() =>
            {
                AppendLog($"New request #{id} saved in the database.");
                _ = LoadRequestsAsync();
            });

            Load += async (s, e) =>
            {
                split.SplitterDistance = Math.Max(100, split.Height * 45 / 100);
                await LoadRequestsAsync();
            };
            FormClosing += ServerForm_FormClosing;

            UpdateState();
        }

        // ================= UI =================

        private void BuildUi()
        {
            // Scale positions together with the Windows display scaling (DPI),
            // otherwise labels overlap the text boxes on 125% / 150% screens.
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Text = "Network Server - School Management System";
            Size = new Size(1150, 720);
            MinimumSize = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(240, 244, 250);
            Font = new Font("Segoe UI", 9.5F);

            // ----- center: log (top) + requests (bottom) -----
            split.Dock = DockStyle.Fill;
            split.Orientation = Orientation.Horizontal;

            txtLog.Dock = DockStyle.Fill;
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = Color.White;
            txtLog.Font = new Font("Consolas", 9.5F);

            var grpLog = new GroupBox { Text = "Server log", Dock = DockStyle.Fill, Padding = new Padding(8) };
            grpLog.Controls.Add(txtLog);
            split.Panel1.Controls.Add(grpLog);

            dgvRequests.Dock = DockStyle.Fill;
            dgvRequests.ReadOnly = true;
            dgvRequests.AllowUserToAddRows = false;
            dgvRequests.RowHeadersVisible = false;
            dgvRequests.MultiSelect = false;
            dgvRequests.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvRequests.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvRequests.BackgroundColor = Color.White;

            var pnlReply = new Panel { Dock = DockStyle.Bottom, Height = 46 };
            pnlReply.Controls.Add(new Label { Text = "Reply:", Left = 5, Top = 14, AutoSize = true });
            txtReply.Left = 55; txtReply.Top = 10; txtReply.Width = 330;
            pnlReply.Controls.Add(txtReply);
            StyleButton(btnApprove, "Approve", 395, 8, 90, Color.FromArgb(46, 158, 79));
            StyleButton(btnReject, "Reject", 495, 8, 90, Color.FromArgb(192, 57, 43));
            StyleButton(btnRefresh, "Refresh", 595, 8, 90, Color.FromArgb(31, 58, 147));
            btnApprove.Click += async (s, e) => await ChangeRequestStatusAsync("Approved");
            btnReject.Click += async (s, e) => await ChangeRequestStatusAsync("Rejected");
            btnRefresh.Click += async (s, e) => await LoadRequestsAsync();
            pnlReply.Controls.Add(btnApprove);
            pnlReply.Controls.Add(btnReject);
            pnlReply.Controls.Add(btnRefresh);

            var grpRequests = new GroupBox
            {
                Text = "Student requests (from clients)",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            grpRequests.Controls.Add(dgvRequests);
            grpRequests.Controls.Add(pnlReply);
            split.Panel2.Controls.Add(grpRequests);

            // ----- left: connected clients -----
            var pnlLeft = new Panel { Dock = DockStyle.Left, Width = 250, Padding = new Padding(8) };
            lstClients.Dock = DockStyle.Fill;
            lblClients.Dock = DockStyle.Top;
            lblClients.Height = 26;
            lblClients.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblClients.Text = "Connected clients (0)";
            pnlLeft.Controls.Add(lstClients);
            pnlLeft.Controls.Add(lblClients);

            // ----- bottom: broadcast -----
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 52 };
            pnlBottom.Controls.Add(new Label { Text = "Announcement:", Left = 12, Top = 17, AutoSize = true });
            txtBroadcast.Left = 120; txtBroadcast.Top = 13; txtBroadcast.Width = 600;
            pnlBottom.Controls.Add(txtBroadcast);
            StyleButton(btnBroadcast, "Broadcast to all", 735, 11, 150, Color.FromArgb(31, 58, 147));
            btnBroadcast.Click += btnBroadcast_Click;
            pnlBottom.Controls.Add(btnBroadcast);

            // ----- top: start / stop -----
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Color.FromArgb(26, 60, 142) };
            pnlTop.Controls.Add(new Label
            {
                Text = "Port:", Left = 15, Top = 18, AutoSize = true, ForeColor = Color.White
            });
            nudPort.Left = 60; nudPort.Top = 14; nudPort.Width = 80;
            nudPort.Minimum = 1; nudPort.Maximum = 65535;
            nudPort.Value = NetProtocol.DefaultPort;
            pnlTop.Controls.Add(nudPort);
            StyleButton(btnStart, "Start Server", 160, 12, 120, Color.FromArgb(46, 158, 79));
            StyleButton(btnStop, "Stop Server", 290, 12, 120, Color.FromArgb(192, 57, 43));
            btnStart.Click += btnStart_Click;
            btnStop.Click += btnStop_Click;
            pnlTop.Controls.Add(btnStart);
            pnlTop.Controls.Add(btnStop);
            lblStatus.Left = 430; lblStatus.Top = 18; lblStatus.AutoSize = true;
            lblStatus.ForeColor = Color.White;
            lblStatus.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            pnlTop.Controls.Add(lblStatus);

            // Fill control first, then the docked ones.
            Controls.Add(split);
            Controls.Add(pnlLeft);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);
        }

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

        // Server events come from background Tasks, so every UI change is posted
        // back to the UI thread first.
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

        private void AppendLog(string message)
        {
            if (txtLog.TextLength > 200000)
                txtLog.Clear();

            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        }

        private void RefreshClients()
        {
            lstClients.Items.Clear();

            List<ConnectedClient> clients = server.GetClients();

            foreach (ConnectedClient client in clients)
                lstClients.Items.Add(client.DisplayName);

            lblClients.Text = $"Connected clients ({clients.Count})";
        }

        // Enable / disable controls according to the server state.
        private void UpdateState()
        {
            bool running = server.IsRunning;

            btnStart.Enabled = !running;
            btnStop.Enabled = running;
            nudPort.Enabled = !running;
            btnBroadcast.Enabled = running;
            txtBroadcast.Enabled = running;

            lblStatus.Text = running
                ? $"Status: Listening on port {(int)nudPort.Value}"
                : "Status: Stopped";
        }

        // ================= start / stop =================

        private void btnStart_Click(object? sender, EventArgs e)
        {
            if (server.IsRunning)
            {
                MessageBox.Show("The server is already running.", "Server",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int port = (int)nudPort.Value;

            if (port < 1 || port > 65535)
            {
                MessageBox.Show("The port must be between 1 and 65535.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                server.Start(port);
            }
            catch (SocketException ex)
            {
                AppendLog("Network error: " + ex.Message);
                MessageBox.Show(
                    "Could not start the server. The port may already be in use.\n\n" + ex.Message,
                    "Network Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                AppendLog("Could not start the server: " + ex.Message);
                MessageBox.Show("Could not start the server:\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            UpdateState();
        }

        private async void btnStop_Click(object? sender, EventArgs e)
        {
            if (!server.IsRunning)
            {
                MessageBox.Show("The server is not running.", "Server",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            btnStop.Enabled = false;

            try
            {
                await server.StopAsync();
            }
            catch (Exception ex)
            {
                AppendLog("Error while stopping: " + ex.Message);
            }
            finally
            {
                UpdateState();
                RefreshClients();
            }
        }

        // ================= broadcast =================

        private async void btnBroadcast_Click(object? sender, EventArgs e)
        {
            string text = txtBroadcast.Text.Trim();

            if (!server.IsRunning)
            {
                MessageBox.Show("Start the server first.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (text.Length == 0)
            {
                MessageBox.Show("Please type the announcement.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                int count = await server.BroadcastAsync(text);

                if (count == 0)
                    AppendLog("No clients are connected, nobody received the announcement.");

                txtBroadcast.Clear();
            }
            catch (Exception ex)
            {
                AppendLog("Broadcast failed: " + ex.Message);
            }
        }

        // ================= requests (database) =================

        private async Task LoadRequestsAsync()
        {
            try
            {
                DataTable table = await Task.Run(() => RequestData.GetAll());

                if (!IsDisposed)
                    dgvRequests.DataSource = table;
            }
            catch (Exception ex)
            {
                AppendLog("Could not load the requests: " + ex.Message);
            }
        }

        private async Task ChangeRequestStatusAsync(string status)
        {
            if (dgvRequests.CurrentRow == null)
            {
                MessageBox.Show("Select a request from the table first.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int requestId = Convert.ToInt32(dgvRequests.CurrentRow.Cells["RequestID"].Value);
            string reply = txtReply.Text.Trim();

            try
            {
                await Task.Run(() => RequestData.UpdateStatus(requestId, status, reply));
                await server.NotifyRequestUpdateAsync(requestId, status, reply);
                txtReply.Clear();
                await LoadRequestsAsync();
            }
            catch (Exception ex)
            {
                AppendLog("Could not update the request: " + ex.Message);
                MessageBox.Show("Could not update the request:\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================= closing =================

        // Closing the window stops the listener and closes every client connection.
        private void ServerForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            server.Stop();
        }
    }
}
