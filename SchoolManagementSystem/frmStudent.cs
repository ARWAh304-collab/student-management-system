
using System;
using System.Windows.Forms;

namespace SchoolManagementSystem
{
    public partial class frmStudent : Form
    {
        public frmStudent()
        {
            InitializeComponent();

            btnAdd.Click += btnAdd_Click;
            btnUpdate.Click += btnUpdate_Click;
            btnDelete.Click += btnDelete_Click;
            btnClear.Click += btnClear_Click;
            dgvStudents.CellClick += dgvStudents_CellClick;
            txtSearch.TextChanged += txtSearch_TextChanged;
        }

        private void frmStudent_Load(object sender, EventArgs e)
        {
            if (dgvStudents.Columns.Count == 0)
            {
                dgvStudents.Columns.Add("ID", "ID");
                dgvStudents.Columns.Add("Name", "Full Name");
                dgvStudents.Columns.Add("Phone", "Phone");
                dgvStudents.Columns.Add("Address", "Address");
                dgvStudents.Columns.Add("Birth", "Birth Date");
                dgvStudents.Columns.Add("Gender", "Gender");
                dgvStudents.Columns.Add("Class", "Class");
            }

            LoadClassesCombo();
            LoadStudents();
        }

        // Classes come from the Classes table
        private void LoadClassesCombo()
        {
            try
            {
                cmbClass.DataSource = ClassData.GetLookup();
                cmbClass.DisplayMember = "ClassName";
                cmbClass.ValueMember = "ClassID";
                cmbClass.DropDownStyle = ComboBoxStyle.DropDownList;
                cmbClass.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
            }
        }

        // Read all students from the database into the grid
        private void LoadStudents()
        {
            try
            {
                dgvStudents.Rows.Clear();

                foreach (StudentInfo student in StudentData.GetAll())
                {
                    dgvStudents.Rows.Add(
                        student.ID,
                        student.Name,
                        student.Phone,
                        student.Address,
                        student.Birth,
                        student.Gender,
                        student.Class
                    );
                }

                txtSearch_TextChanged(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
            }
        }

        private StudentInfo ReadForm(string id)
        {
            return new StudentInfo
            {
                ID = id,
                Name = txtName.Text.Trim(),
                Phone = txtPhone.Text.Trim(),
                Address = txtAddress.Text.Trim(),
                Birth = dtpBirth.Value.ToString("yyyy-MM-dd"),
                Gender = cmbGender.Text,
                ClassId = cmbClass.SelectedValue == null
                    ? null : Convert.ToInt32(cmbClass.SelectedValue)
            };
        }

        // Add Student
        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtId.Text))
            {
                MessageBox.Show("Please enter the student ID.");
                return;
            }

            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("Please enter the student name.");
                return;
            }

            if (cmbGender.SelectedIndex == -1 ||
                cmbClass.SelectedIndex == -1)
            {
                MessageBox.Show("Please select gender and class.");
                return;
            }

            string id = txtId.Text.Trim();

            try
            {
                if (StudentData.Exists(id))
                {
                    MessageBox.Show("This ID already exists.");
                    return;
                }

                StudentData.Add(ReadForm(id));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
                return;
            }

            LoadStudents();
            ClearFields();
            MessageBox.Show("Student added successfully.");
        }

        // Update Student
        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (dgvStudents.CurrentRow == null ||
                dgvStudents.CurrentRow.IsNewRow)
            {
                MessageBox.Show("Select a student from the table first.");
                return;
            }

            if (string.IsNullOrWhiteSpace(txtName.Text) ||
                cmbGender.SelectedIndex == -1 ||
                cmbClass.SelectedIndex == -1)
            {
                MessageBox.Show("Please fill in the name, gender and class.");
                return;
            }

            string id = dgvStudents.CurrentRow.Cells[0].Value?.ToString() ?? "";

            try
            {
                StudentData.Update(ReadForm(id));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
                return;
            }

            LoadStudents();
            MessageBox.Show("Student updated successfully.");
        }

        // Delete Student
        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (dgvStudents.CurrentRow == null ||
                dgvStudents.CurrentRow.IsNewRow)
            {
                MessageBox.Show("Select a student from the table first.");
                return;
            }

            if (MessageBox.Show(
                "Delete this student?",
                "Confirm",
                MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                string id = dgvStudents.CurrentRow.Cells[0].Value?.ToString() ?? "";

                try
                {
                    StudentData.Delete(id);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Database error: " + ex.Message);
                    return;
                }

                LoadStudents();
                ClearFields();
            }
        }

        // Clear Fields
        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        private void ClearFields()
        {
            txtId.Clear();
            txtName.Clear();
            txtPhone.Clear();
            txtAddress.Clear();

            cmbGender.SelectedIndex = -1;
            cmbClass.SelectedIndex = -1;

            dtpBirth.Value = DateTime.Now;
        }

        // Select Student
        private void dgvStudents_CellClick(
            object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            var r = dgvStudents.Rows[e.RowIndex];

            txtId.Text = r.Cells[0].Value?.ToString();
            txtName.Text = r.Cells[1].Value?.ToString();
            txtPhone.Text = r.Cells[2].Value?.ToString();
            txtAddress.Text = r.Cells[3].Value?.ToString();

            if (DateTime.TryParse(
                r.Cells[4].Value?.ToString(), out var d))
            {
                dtpBirth.Value = d;
            }

            cmbGender.SelectedIndex =
                cmbGender.FindStringExact(r.Cells[5].Value?.ToString() ?? "");
            cmbClass.SelectedIndex =
                cmbClass.FindStringExact(r.Cells[6].Value?.ToString() ?? "");
        }

        // Search Student
        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            dgvStudents.CurrentCell = null;

            foreach (DataGridViewRow row in dgvStudents.Rows)
            {
                bool match = row.Cells[1].Value?.ToString()
                    .Contains(
                        txtSearch.Text,
                        StringComparison.OrdinalIgnoreCase
                    ) ?? false;

                row.Visible = match || string.IsNullOrEmpty(txtSearch.Text);
            }
        }

        // Designer Events
        private void txtId_TextChanged(object sender, EventArgs e) { }
        private void textBox1_TextChanged(object sender, EventArgs e) { }
        private void textBox2_TextChanged(object sender, EventArgs e) { }
        private void textBox4_TextChanged(object sender, EventArgs e) { }
        private void lblAddress_Click(object sender, EventArgs e) { }
        private void label5_Click(object sender, EventArgs e) { }
    }
}
