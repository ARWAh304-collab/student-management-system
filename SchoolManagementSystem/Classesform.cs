using System;
using System.Data;
using System.Windows.Forms;

namespace SchoolManagementSystem
{
    public partial class Classesform : Form
    {
        private DataTable classesTable = new DataTable();
        private int selectedClassID = 0;

        public Classesform()
        {
            InitializeComponent();

            this.dgvClasses.CellClick += new DataGridViewCellEventHandler(this.dgvClasses_CellClick);
            this.btnAdd.Click += new EventHandler(this.btnAdd_Click);
            this.btnUpdate.Click += new EventHandler(this.btnUpdate_Click);
            this.btnDelete.Click += new EventHandler(this.btnDelete_Click);
            this.txtSearch.TextChanged += new EventHandler(this.txtSearch_TextChanged);
        }

        private void Classesform_Load(object sender, EventArgs e)
        {
            LoadTeachers();
            LoadClasses();
        }

        // Read classes from the database
        private void LoadClasses()
        {
            try
            {
                classesTable = ClassData.GetAll();
                dgvClasses.DataSource = classesTable;

                if (dgvClasses.Columns.Contains("TeacherID"))
                    dgvClasses.Columns["TeacherID"].Visible = false;

                txtSearch_TextChanged(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
            }
        }

        // Populate teachers combo box from the Teachers table
        private void LoadTeachers()
        {
            try
            {
                cmbTeachers.DataSource = TeacherData.GetLookup();
                cmbTeachers.DisplayMember = "TeacherName";
                cmbTeachers.ValueMember = "TeacherID";
                cmbTeachers.DropDownStyle = ComboBoxStyle.DropDownList;
                cmbTeachers.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
            }
        }

        private int? SelectedTeacherId() =>
            cmbTeachers.SelectedValue == null
                ? null
                : Convert.ToInt32(cmbTeachers.SelectedValue);

        // Add class
        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtClassName.Text) ||
                string.IsNullOrWhiteSpace(txtGrade.Text))
            {
                MessageBox.Show(
                    "Please enter both the Class Name and Grade Level!",
                    "Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            try
            {
                ClassData.Add(
                    txtClassName.Text.Trim(),
                    txtGrade.Text.Trim(),
                    SelectedTeacherId());
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
                return;
            }

            MessageBox.Show(
                "Class added successfully!",
                "Success",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            LoadClasses();
            ClearFields();
        }

        // Select class
        private void dgvClasses_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.RowIndex < dgvClasses.Rows.Count)
            {
                DataGridViewRow row = dgvClasses.Rows[e.RowIndex];

                if (row.Cells["ClassID"].Value != null &&
                    row.Cells["ClassID"].Value != DBNull.Value)
                {
                    selectedClassID = Convert.ToInt32(row.Cells["ClassID"].Value);

                    txtClassName.Text = row.Cells["ClassName"].Value?.ToString() ?? "";
                    txtGrade.Text = row.Cells["GradeLevel"].Value?.ToString() ?? "";

                    object teacherId = row.Cells["TeacherID"].Value;

                    if (teacherId == null || teacherId == DBNull.Value)
                        cmbTeachers.SelectedIndex = -1;
                    else
                        cmbTeachers.SelectedValue = Convert.ToInt32(teacherId);
                }
            }
        }

        // Update class
        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedClassID == 0)
            {
                MessageBox.Show(
                    "Please select a class to update!",
                    "Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtClassName.Text) ||
                string.IsNullOrWhiteSpace(txtGrade.Text))
            {
                MessageBox.Show(
                    "Please enter both the Class Name and Grade Level!",
                    "Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            try
            {
                ClassData.Update(
                    selectedClassID,
                    txtClassName.Text.Trim(),
                    txtGrade.Text.Trim(),
                    SelectedTeacherId());
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
                return;
            }

            MessageBox.Show(
                "Class updated successfully!",
                "Success",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            LoadClasses();
            ClearFields();
        }

        // Delete class
        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (selectedClassID == 0)
            {
                MessageBox.Show(
                    "Please select a class to delete!",
                    "Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(
                "Delete this class? Students in it will become unassigned.",
                "Confirm",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                ClassData.Delete(selectedClassID);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
                return;
            }

            MessageBox.Show(
                "Class deleted successfully!",
                "Success",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            LoadClasses();
            ClearFields();
        }

        private void ClearFields()
        {
            txtClassName.Clear();
            txtGrade.Clear();
            cmbTeachers.SelectedIndex = -1;
            selectedClassID = 0;
        }

        private void button4_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        // Search
        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            if (classesTable != null)
            {
                string filter = txtSearch.Text.Trim()
                    .Replace("'", "''")
                    .Replace("[", "[[]");

                if (filter == "")
                {
                    classesTable.DefaultView.RowFilter = "";
                }
                else
                {
                    classesTable.DefaultView.RowFilter =
                        $"ClassName LIKE '%{filter}%' OR GradeLevel LIKE '%{filter}%' OR TeacherName LIKE '%{filter}%'";
                }
            }
        }

        private void label1_Click(object sender, EventArgs e) { }
        private void groupBox2_Enter(object sender, EventArgs e) { }
        private void txtClassName_TextChanged(object sender, EventArgs e) { }
        private void txtGrade_TextChanged(object sender, EventArgs e) { }
    }
}
