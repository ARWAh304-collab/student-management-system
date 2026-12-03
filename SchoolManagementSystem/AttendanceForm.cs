
using System;
using System.Data;
using System.Windows.Forms;

namespace SchoolManagementSystem
{
    public partial class AttendanceForm : Form
    {
        private DataTable attendanceTable = new DataTable();

        public AttendanceForm()
        {
            InitializeComponent();

            SetupGrid();

            dtpAttendanceDate.ValueChanged += dtpAttendanceDate_ValueChanged;
            dtpAttendanceDate.MaxDate = DateTime.Today;
            dtpAttendanceDate.Value = DateTime.Today;

            LoadAttendance();
        }

        private void AttendanceForm_Load(object? sender, EventArgs e)
        {
        }

        // Build the grid columns once
        private void SetupGrid()
        {
            dgvAttendance.AutoGenerateColumns = false;
            dgvAttendance.Columns.Clear();

            dgvAttendance.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "StudentID",
                DataPropertyName = "StudentID",
                HeaderText = "Student ID",
                ReadOnly = true
            });

            dgvAttendance.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "StudentName",
                DataPropertyName = "StudentName",
                HeaderText = "Student Name",
                ReadOnly = true
            });

            dgvAttendance.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Class",
                DataPropertyName = "Class",
                HeaderText = "Class",
                ReadOnly = true
            });

            var statusColumn = new DataGridViewComboBoxColumn
            {
                Name = "Status",
                HeaderText = "Attendance Status",
                DataPropertyName = "Status",
                DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox
            };

            statusColumn.Items.Add("Not Marked");
            statusColumn.Items.Add("Present");
            statusColumn.Items.Add("Absent");

            dgvAttendance.Columns.Add(statusColumn);

            dgvAttendance.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            dgvAttendance.AllowUserToAddRows = false;
            dgvAttendance.RowHeadersVisible = false;
            dgvAttendance.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;
        }

        // Load every student with his saved status for the selected date
        private void LoadAttendance()
        {
            try
            {
                attendanceTable = AttendanceData.GetForDate(dtpAttendanceDate.Value);
                dgvAttendance.DataSource = attendanceTable;
                txtSearch_TextChanged(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
            }
        }

        private void dtpAttendanceDate_ValueChanged(object? sender, EventArgs e)
        {
            LoadAttendance();
        }

        private void txtSearch_TextChanged(object? sender, EventArgs e)
        {
            string search = txtSearch.Text.Trim()
                .Replace("'", "''")
                .Replace("[", "[[]");

            attendanceTable.DefaultView.RowFilter =
                $"StudentName LIKE '%{search}%'";
        }

        private void btnPresentAll_Click(object? sender, EventArgs e)
        {
            foreach (DataRow row in attendanceTable.Rows)
            {
                row["Status"] = "Present";
            }
        }

        private void btnSave_Click(object? sender, EventArgs e)
        {
            dgvAttendance.EndEdit();

            try
            {
                AttendanceData.Save(dtpAttendanceDate.Value, attendanceTable);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Database error: " + ex.Message,
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            MessageBox.Show(
                "Attendance saved successfully!",
                "Success",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }

        private void btnClear_Click(object? sender, EventArgs e)
        {
            foreach (DataRow row in attendanceTable.Rows)
            {
                row["Status"] = "Not Marked";
            }

            txtSearch.Clear();
        }

        private void dgvAttendance_CellContentClick(
            object? sender, DataGridViewCellEventArgs e)
        {
        }
    }
}
