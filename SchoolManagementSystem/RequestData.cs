using System.Data;

namespace SchoolManagementSystem
{
    // Database access for the StudentRequests table
    // (requests that clients send to the server over TCP).
    public static class RequestData
    {
        // Inserts a request and returns its new ID.
        public static int Add(string studentId, string clientName, string text)
        {
            object? id = Db.Scalar(
                @"INSERT INTO StudentRequests(StudentID, ClientName, RequestText)
                  OUTPUT INSERTED.RequestID
                  VALUES(@s, @c, @t)",
                Db.P("@s", studentId), Db.P("@c", clientName), Db.P("@t", text));

            return Convert.ToInt32(id);
        }

        public static DataTable GetAll() =>
            Db.GetTable(
                @"SELECT r.RequestID, r.StudentID, s.Name AS StudentName,
                         r.ClientName, r.RequestText, r.Status,
                         ISNULL(r.AdminReply, '') AS AdminReply, r.CreatedAt
                  FROM StudentRequests r
                  JOIN Students s ON s.StudentID = r.StudentID
                  ORDER BY r.RequestID DESC");

        public static string? GetClientName(int requestId)
        {
            object? v = Db.Scalar(
                "SELECT ClientName FROM StudentRequests WHERE RequestID=@id",
                Db.P("@id", requestId));

            return v == null || v == DBNull.Value ? null : v.ToString();
        }

        public static void UpdateStatus(int requestId, string status, string reply) =>
            Db.Execute(
                "UPDATE StudentRequests SET Status=@s, AdminReply=@r WHERE RequestID=@id",
                Db.P("@s", status), Db.P("@r", reply), Db.P("@id", requestId));
    }
}
