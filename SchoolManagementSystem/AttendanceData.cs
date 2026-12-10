using Microsoft.Data.SqlClient;
using System.Data;

namespace SchoolManagementSystem
{
    // Database access for the Attendance table.
    public static class AttendanceData
    {
        // Every student with his status on the chosen date ("Not Marked" if no record).
        public static DataTable GetForDate(DateTime date) =>
            Db.GetTable(
                @"SELECT s.StudentID, s.Name AS StudentName,
                         ISNULL(c.ClassName, '') AS Class,
                         ISNULL(a.Status, 'Not Marked') AS Status
                  FROM Students s
                  LEFT JOIN Classes c ON c.ClassID = s.ClassID
                  LEFT JOIN Attendance a ON a.StudentID = s.StudentID
                                        AND a.AttendanceDate = @d
                  ORDER BY s.StudentID",
                Db.P("@d", date.Date));

        // Saves all rows in one transaction (insert or update, delete when "Not Marked").
        public static void Save(DateTime date, DataTable table)
        {
            using var con = Db.GetConnection();
            con.Open();
            using var tx = con.BeginTransaction();

            try
            {
                foreach (DataRow row in table.Rows)
                {
                    string status = row["Status"].ToString() ?? "Not Marked";

                    using var cmd = con.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.Parameters.AddWithValue("@id", row["StudentID"].ToString()!);
                    cmd.Parameters.AddWithValue("@d", date.Date);

                    if (status == "Present" || status == "Absent")
                    {
                        cmd.CommandText =
                            @"IF EXISTS (SELECT 1 FROM Attendance WHERE StudentID=@id AND AttendanceDate=@d)
                                  UPDATE Attendance SET Status=@s WHERE StudentID=@id AND AttendanceDate=@d
                              ELSE
                                  INSERT INTO Attendance(StudentID, AttendanceDate, Status) VALUES(@id, @d, @s)";
                        cmd.Parameters.AddWithValue("@s", status);
                    }
                    else
                    {
                        cmd.CommandText =
                            "DELETE FROM Attendance WHERE StudentID=@id AND AttendanceDate=@d";
                    }

                    cmd.ExecuteNonQuery();
                }

                tx.Commit();
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        // Total Present / Absent days of one student (used by the network server)
        public static (int Present, int Absent) GetStudentSummary(string studentId)
        {
            DataTable t = Db.GetTable(
                @"SELECT
                    ISNULL(SUM(CASE WHEN Status='Present' THEN 1 ELSE 0 END), 0) AS Present,
                    ISNULL(SUM(CASE WHEN Status='Absent'  THEN 1 ELSE 0 END), 0) AS Absent
                  FROM Attendance WHERE StudentID=@id",
                Db.P("@id", studentId));

            return (Convert.ToInt32(t.Rows[0]["Present"]),
                    Convert.ToInt32(t.Rows[0]["Absent"]));
        }

        public static int CountToday(string status) =>
            Convert.ToInt32(Db.Scalar(
                "SELECT COUNT(*) FROM Attendance WHERE AttendanceDate=@d AND Status=@s",
                Db.P("@d", DateTime.Today), Db.P("@s", status)));
    }
}
