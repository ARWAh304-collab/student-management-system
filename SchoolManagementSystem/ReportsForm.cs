using System.Data;
using System.Text;

namespace SchoolManagementSystem
{
    // Progress information sent from background work to the UI.
    public record ProgressInfo(int Percent, string Message);

    // One row of the attendance statistics report.
    public class ClassStat
    {
        public string ClassName { get; set; } = "";
        public int Students { get; set; }
        public int Present { get; set; }
        public int Absent { get; set; }
        public string Rate =>
            Present + Absent == 0 ? "-" : $"{Present * 100 / (Present + Absent)}%";
    }

    // Reports & background processing screen.
    //  1) Attendance statistics: Task.Run + async/await + IProgress<T> + CancellationToken
    //     + lock (several tasks add their results to one shared list)
    //  2) Export students to CSV: a dedicated worker Thread + CancellationToken
    //     + thread-safe UI updates with InvokeRequired / BeginInvoke
    public class ReportsForm : Form
    {
        // ----- statistics controls -----
        private readonly DateTimePicker dtpFrom = new DateTimePicker();
        private readonly DateTimePicker dtpTo = new DateTimePicker();
        private readonly NumericUpDown nudStatsDelay = new NumericUpDown();
        private readonly Button btnStatsStart = new Button();
        private readonly Button btnStatsCancel = new Button();
        private readonly ProgressBar progressStats = new ProgressBar();
        private readonly Label lblStatsStatus = new Label();
        private readonly DataGridView dgvStats = new DataGridView();

        // ----- export controls -----
        private readonly NumericUpDown nudExportDelay = new NumericUpDown();
        private readonly Button btnExportStart = new Button();
        private readonly Button btnExportCancel = new Button();
        private readonly ProgressBar progressExport = new ProgressBar();
        private readonly Label lblExportStatus = new Label();

        private readonly ListBox lstLog = new ListBox();

        private CancellationTokenSource? statsCts;
        private CancellationTokenSource? exportCts;
        private Thread? exportThread;

        public ReportsForm()
        {
            BuildUi();
            FormClosing += ReportsForm_FormClosing;
            Load += (s, e) =>
                Log("Ready. The UI thread id is " + Environment.CurrentManagedThreadId + ".");
        }

        // ================= UI =================

        private void BuildUi()
        {
            // Scale positions together with the Windows display scaling (DPI),
            // otherwise labels overlap the text boxes on 125% / 150% screens.
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Text = "Reports & Background Processing";
            Size = new Size(1000, 720);
            MinimumSize = new Size(900, 650);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(240, 244, 250);
            Font = new Font("Segoe UI", 9.5F);

            // log (fills the remaining space) - added first so it is docked last
            lstLog.Dock = DockStyle.Fill;
            lstLog.HorizontalScrollbar = true;
            var grpLog = new GroupBox { Text = "Activity log", Dock = DockStyle.Fill, Padding = new Padding(8) };
            grpLog.Controls.Add(lstLog);

            var grpExport = new GroupBox
            {
                Text = "Export students to CSV (worker Thread)",
                Dock = DockStyle.Top,
                Height = 130
            };
            BuildExportGroup(grpExport);

            var grpStats = new GroupBox
            {
                Text = "Attendance statistics per class (Task + async/await)",
                Dock = DockStyle.Top,
                Height = 340
            };
            BuildStatsGroup(grpStats);

            Controls.Add(grpLog);
            Controls.Add(grpExport);
            Controls.Add(grpStats);
        }

        private void BuildStatsGroup(GroupBox grp)
        {
            grp.Controls.Add(new Label { Text = "From:", Left = 15, Top = 32, AutoSize = true });
            dtpFrom.Left = 65; dtpFrom.Top = 28; dtpFrom.Width = 130;
            dtpFrom.Format = DateTimePickerFormat.Short;
            dtpFrom.Value = DateTime.Today.AddDays(-30);
            grp.Controls.Add(dtpFrom);

            grp.Controls.Add(new Label { Text = "To:", Left = 215, Top = 32, AutoSize = true });
            dtpTo.Left = 245; dtpTo.Top = 28; dtpTo.Width = 130;
            dtpTo.Format = DateTimePickerFormat.Short;
            dtpTo.Value = DateTime.Today;
            grp.Controls.Add(dtpTo);

            grp.Controls.Add(new Label
            {
                Text = "Delay per class (ms):",
                Left = 400, Top = 32, AutoSize = true
            });
            nudStatsDelay.Left = 545; nudStatsDelay.Top = 28; nudStatsDelay.Width = 70;
            nudStatsDelay.Minimum = 0; nudStatsDelay.Maximum = 5000;
            nudStatsDelay.Increment = 100; nudStatsDelay.Value = 500;
            grp.Controls.Add(nudStatsDelay);

            grp.Controls.Add(new Label
            {
                Text = "(slows each class down so you can watch the progress and test Cancel)",
                Left = 625, Top = 32, AutoSize = true, ForeColor = Color.Gray
            });

            StyleButton(btnStatsStart, "Generate Statistics", 15, 68, 160, Color.FromArgb(46, 158, 79));
            StyleButton(btnStatsCancel, "Cancel", 185, 68, 100, Color.FromArgb(192, 57, 43));
            btnStatsCancel.Enabled = false;
            btnStatsStart.Click += btnStatsStart_Click;
            btnStatsCancel.Click += btnStatsCancel_Click;
            grp.Controls.Add(btnStatsStart);
            grp.Controls.Add(btnStatsCancel);

            progressStats.Left = 300; progressStats.Top = 72; progressStats.Width = 380; progressStats.Height = 24;
            progressStats.Minimum = 0; progressStats.Maximum = 100;
            grp.Controls.Add(progressStats);

            lblStatsStatus.Left = 695; lblStatsStatus.Top = 75; lblStatsStatus.AutoSize = true;
            lblStatsStatus.Text = "Ready";
            grp.Controls.Add(lblStatsStatus);

            dgvStats.Left = 15; dgvStats.Top = 112; dgvStats.Width = 950; dgvStats.Height = 215;
            dgvStats.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            dgvStats.ReadOnly = true;
            dgvStats.AllowUserToAddRows = false;
            dgvStats.RowHeadersVisible = false;
            dgvStats.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvStats.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvStats.BackgroundColor = Color.White;
            grp.Controls.Add(dgvStats);
        }

        private void BuildExportGroup(GroupBox grp)
        {
            grp.Controls.Add(new Label
            {
                Text = "Delay per student (ms):",
                Left = 15, Top = 32, AutoSize = true
            });
            nudExportDelay.Left = 165; nudExportDelay.Top = 28; nudExportDelay.Width = 70;
            nudExportDelay.Minimum = 0; nudExportDelay.Maximum = 2000;
            nudExportDelay.Increment = 50; nudExportDelay.Value = 100;
            grp.Controls.Add(nudExportDelay);

            StyleButton(btnExportStart, "Export to CSV...", 15, 68, 160, Color.FromArgb(31, 58, 147));
            StyleButton(btnExportCancel, "Cancel", 185, 68, 100, Color.FromArgb(192, 57, 43));
            btnExportCancel.Enabled = false;
            btnExportStart.Click += btnExportStart_Click;
            btnExportCancel.Click += btnExportCancel_Click;
            grp.Controls.Add(btnExportStart);
            grp.Controls.Add(btnExportCancel);

            progressExport.Left = 300; progressExport.Top = 72; progressExport.Width = 380; progressExport.Height = 24;
            progressExport.Minimum = 0; progressExport.Maximum = 100;
            grp.Controls.Add(progressExport);

            lblExportStatus.Left = 695; lblExportStatus.Top = 75; lblExportStatus.AutoSize = true;
            lblExportStatus.Text = "Ready";
            grp.Controls.Add(lblExportStatus);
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

        // ================= Thread-safe log =================

        // Can be called from ANY thread. A ListBox may only be touched by the UI thread,
        // so when called from a worker thread the call is re-posted to the UI thread.
        private void Log(string message)
        {
            if (IsDisposed || !lstLog.IsHandleCreated)
                return;

            if (lstLog.InvokeRequired)
            {
                try
                {
                    lstLog.BeginInvoke(new Action<string>(Log), message);
                }
                catch (InvalidOperationException ex)
                {
                    System.Diagnostics.Debug.WriteLine("Log skipped: " + ex.Message);
                }

                return;
            }

            lstLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
            lstLog.TopIndex = lstLog.Items.Count - 1;
        }

        // Runs an action on the UI thread (used by the worker Thread).
        private void UiInvoke(Action action)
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

        // ================= 1) Statistics: Task + async/await =================

        private async void btnStatsStart_Click(object? sender, EventArgs e)
        {
            if (statsCts != null)
                return;

            if (dtpFrom.Value.Date > dtpTo.Value.Date)
            {
                MessageBox.Show("The 'From' date must not be after the 'To' date.",
                    "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            statsCts = new CancellationTokenSource();
            CancellationToken token = statsCts.Token;

            DateTime from = dtpFrom.Value.Date;
            DateTime to = dtpTo.Value.Date;
            int delay = (int)nudStatsDelay.Value;

            // Progress<T> is created on the UI thread, so its callback ALWAYS runs on the
            // UI thread - this is the safe way for background code to update controls.
            var progress = new Progress<ProgressInfo>(p =>
            {
                progressStats.Value = Math.Clamp(p.Percent, 0, 100);
                lblStatsStatus.Text = p.Message;
            });

            SetStatsBusy(true);
            progressStats.Value = 0;
            lblStatsStatus.Text = "Processing...";
            Log("Statistics started.");

            try
            {
                List<ClassStat> results =
                    await ComputeStatisticsAsync(from, to, delay, progress, token);

                dgvStats.DataSource = results;
                progressStats.Value = 100;
                lblStatsStatus.Text = $"Completed ({results.Count} groups)";
                Log("Statistics completed.");
            }
            catch (OperationCanceledException)
            {
                progressStats.Value = 0;
                lblStatsStatus.Text = "Cancelled";
                Log("Statistics cancelled by the user.");
            }
            catch (Exception ex)
            {
                progressStats.Value = 0;
                lblStatsStatus.Text = "Failed";
                Log("Statistics failed: " + ex.Message);

                MessageBox.Show("Could not generate the statistics:\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                // Always restore the GUI so the operation can be started again.
                statsCts?.Dispose();
                statsCts = null;
                SetStatsBusy(false);
            }
        }

        private void btnStatsCancel_Click(object? sender, EventArgs e)
        {
            if (statsCts != null)
            {
                statsCts.Cancel();
                lblStatsStatus.Text = "Cancelling...";
                btnStatsCancel.Enabled = false;
            }
        }

        private void SetStatsBusy(bool busy)
        {
            btnStatsStart.Enabled = !busy;
            btnStatsCancel.Enabled = busy;
            dtpFrom.Enabled = !busy;
            dtpTo.Enabled = !busy;
            nudStatsDelay.Enabled = !busy;
        }

        // Each class is processed by its own Task (max 2 at the same time).
        // The tasks run on thread-pool threads and all add their result to ONE shared
        // list, so that list and the "done" counter are protected with lock.
        private async Task<List<ClassStat>> ComputeStatisticsAsync(
            DateTime from, DateTime to, int delay,
            IProgress<ProgressInfo> progress, CancellationToken token)
        {
            DataTable classes = await Task.Run(() => ClassData.GetLookup(), token);

            var groups = new List<(int? Id, string Name)>();

            foreach (DataRow row in classes.Rows)
                groups.Add((Convert.ToInt32(row["ClassID"]), row["ClassName"].ToString() ?? ""));

            groups.Add((null, "Unassigned"));

            var results = new List<ClassStat>();   // shared resource
            int done = 0;                          // shared resource
            object sync = new object();            // the lock object

            using var limiter = new SemaphoreSlim(2);

            IEnumerable<Task> tasks = groups.Select(g => Task.Run(async () =>
            {
                await limiter.WaitAsync(token);

                try
                {
                    token.ThrowIfCancellationRequested();

                    if (delay > 0)
                        await Task.Delay(delay, token);

                    ClassStat stat = QueryClassStat(g.Id, g.Name, from, to);

                    int finished;

                    lock (sync)
                    {
                        results.Add(stat);
                        finished = ++done;
                    }

                    progress.Report(new ProgressInfo(
                        finished * 100 / groups.Count,
                        $"Processed {finished} of {groups.Count}: {g.Name}"));

                    Log($"'{g.Name}' processed on thread {Environment.CurrentManagedThreadId}.");
                }
                finally
                {
                    limiter.Release();
                }
            }, token));

            await Task.WhenAll(tasks);

            lock (sync)
            {
                return results.OrderBy(r => r.ClassName == "Unassigned").ThenBy(r => r.ClassName).ToList();
            }
        }

        // Plain database work (runs on a worker thread).
        private static ClassStat QueryClassStat(int? classId, string name, DateTime from, DateTime to)
        {
            string where = classId == null ? "s.ClassID IS NULL" : "s.ClassID = @c";

            string sql = $@"
                SELECT COUNT(DISTINCT s.StudentID) AS Students,
                       ISNULL(SUM(CASE WHEN a.Status = 'Present' THEN 1 ELSE 0 END), 0) AS Present,
                       ISNULL(SUM(CASE WHEN a.Status = 'Absent'  THEN 1 ELSE 0 END), 0) AS Absent
                FROM Students s
                LEFT JOIN Attendance a ON a.StudentID = s.StudentID
                                      AND a.AttendanceDate BETWEEN @from AND @to
                WHERE {where}";

            DataTable t = classId == null
                ? Db.GetTable(sql, Db.P("@from", from), Db.P("@to", to))
                : Db.GetTable(sql, Db.P("@from", from), Db.P("@to", to), Db.P("@c", classId.Value));

            DataRow r = t.Rows[0];

            return new ClassStat
            {
                ClassName = name,
                Students = Convert.ToInt32(r["Students"]),
                Present = Convert.ToInt32(r["Present"]),
                Absent = Convert.ToInt32(r["Absent"])
            };
        }

        // ================= 2) CSV export: dedicated worker Thread =================

        private void btnExportStart_Click(object? sender, EventArgs e)
        {
            if (exportThread != null && exportThread.IsAlive)
                return;

            string path;

            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Export students";
                dialog.Filter = "CSV file|*.csv";
                dialog.FileName = "students.csv";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                path = dialog.FileName;
            }

            exportCts = new CancellationTokenSource();
            CancellationToken token = exportCts.Token;
            int delay = (int)nudExportDelay.Value;

            SetExportBusy(true);
            progressExport.Value = 0;
            lblExportStatus.Text = "In progress...";
            Log("Export started: " + path);

            exportThread = new Thread(() => ExportWorker(path, delay, token))
            {
                IsBackground = true,
                Name = "CsvExportThread"
            };

            exportThread.Start();
        }

        private void btnExportCancel_Click(object? sender, EventArgs e)
        {
            if (exportCts != null)
            {
                exportCts.Cancel();
                lblExportStatus.Text = "Cancelling...";
                btnExportCancel.Enabled = false;
            }
        }

        private void SetExportBusy(bool busy)
        {
            btnExportStart.Enabled = !busy;
            btnExportCancel.Enabled = busy;
            nudExportDelay.Enabled = !busy;
        }

        // Runs on the worker thread: it must NEVER touch a control directly,
        // so every UI change goes through UiInvoke / Log.
        private void ExportWorker(string path, int delay, CancellationToken token)
        {
            string finalStatus;

            try
            {
                List<StudentInfo> students = StudentData.GetAll();

                using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
                {
                    writer.WriteLine("ID,Name,Phone,Address,BirthDate,Gender,Class");

                    for (int i = 0; i < students.Count; i++)
                    {
                        token.ThrowIfCancellationRequested();

                        StudentInfo s = students[i];

                        writer.WriteLine(string.Join(",",
                            Csv(s.ID), Csv(s.Name), Csv(s.Phone), Csv(s.Address),
                            Csv(s.Birth), Csv(s.Gender), Csv(s.Class)));

                        // wait between records (returns true if cancel was requested)
                        if (delay > 0 && token.WaitHandle.WaitOne(delay))
                            token.ThrowIfCancellationRequested();

                        int percent = (i + 1) * 100 / students.Count;
                        string text = $"Exported {i + 1} of {students.Count}";

                        UiInvoke(() =>
                        {
                            progressExport.Value = percent;
                            lblExportStatus.Text = text;
                        });
                    }
                }

                finalStatus = $"Completed ({students.Count} students)";
                Log($"Export completed on thread '{Thread.CurrentThread.Name}'.");
            }
            catch (OperationCanceledException)
            {
                finalStatus = "Cancelled";
                DeletePartialFile(path);
                Log("Export cancelled by the user.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                finalStatus = "Failed";
                Log("Export failed (file error): " + ex.Message);
            }
            catch (Exception ex)
            {
                finalStatus = "Failed";
                Log("Export failed: " + ex.Message);
            }
            finally
            {
                // Restore the GUI whatever happened.
                UiInvoke(() =>
                {
                    exportCts?.Dispose();
                    exportCts = null;
                    SetExportBusy(false);
                });
            }

            UiInvoke(() =>
            {
                lblExportStatus.Text = finalStatus;

                if (finalStatus == "Cancelled" || finalStatus == "Failed")
                    progressExport.Value = 0;
            });
        }

        private void DeletePartialFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException ex)
            {
                Log("Could not delete the partial file: " + ex.Message);
            }
        }

        private static string Csv(string? value) =>
            "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

        // ================= closing =================

        // Closing the window must not leave background work running.
        private void ReportsForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            try
            {
                statsCts?.Cancel();
                exportCts?.Cancel();
            }
            catch (ObjectDisposedException ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }
    }
}
