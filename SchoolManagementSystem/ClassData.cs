using System.Data;

namespace SchoolManagementSystem
{
    // Database access for the Classes table.
    public static class ClassData
    {
        // Classes with the teacher name (LEFT JOIN so unassigned classes still appear)
        public static DataTable GetAll() =>
            Db.GetTable(
                @"SELECT c.ClassID, c.ClassName, c.GradeLevel, c.TeacherID,
                         ISNULL(t.Name, 'Not Assigned') AS TeacherName
                  FROM Classes c LEFT JOIN Teachers t ON t.TeacherID = c.TeacherID
                  ORDER BY c.ClassID");

        public static DataTable GetLookup() =>
            Db.GetTable("SELECT ClassID, ClassName FROM Classes ORDER BY ClassName");

        public static int Count() => Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Classes"));

        public static void Add(string name, string grade, int? teacherId) =>
            Db.Execute(
                "INSERT INTO Classes(ClassName, GradeLevel, TeacherID) VALUES(@n, @g, @t)",
                Db.P("@n", name), Db.P("@g", grade), Db.P("@t", teacherId));

        public static void Update(int id, string name, string grade, int? teacherId) =>
            Db.Execute(
                "UPDATE Classes SET ClassName=@n, GradeLevel=@g, TeacherID=@t WHERE ClassID=@id",
                Db.P("@n", name), Db.P("@g", grade), Db.P("@t", teacherId), Db.P("@id", id));

        public static void Delete(int id) =>
            Db.Execute("DELETE FROM Classes WHERE ClassID=@id", Db.P("@id", id));
    }
}
