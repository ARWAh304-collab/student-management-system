using System.Data;

namespace SchoolManagementSystem
{
    public class StudentInfo
    {
        public string ID { get; set; } = "";
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public string Birth { get; set; } = "";
        public string Gender { get; set; } = "";
        public string Class { get; set; } = "";
        public int? ClassId { get; set; }
    }

    // Database access for the Students table.
    public static class StudentData
    {
        public static List<StudentInfo> GetAll()
        {
            var list = new List<StudentInfo>();
            var table = Db.GetTable(
                @"SELECT s.StudentID, s.Name, s.Phone, s.Address, s.BirthDate, s.Gender,
                         s.ClassID, ISNULL(c.ClassName, '') AS ClassName
                  FROM Students s LEFT JOIN Classes c ON c.ClassID = s.ClassID
                  ORDER BY s.StudentID");

            foreach (DataRow r in table.Rows)
            {
                list.Add(new StudentInfo
                {
                    ID = r["StudentID"].ToString()!,
                    Name = r["Name"].ToString()!,
                    Phone = r["Phone"] == DBNull.Value ? "" : r["Phone"].ToString()!,
                    Address = r["Address"] == DBNull.Value ? "" : r["Address"].ToString()!,
                    Birth = r["BirthDate"] == DBNull.Value
                        ? "" : ((DateTime)r["BirthDate"]).ToString("yyyy-MM-dd"),
                    Gender = r["Gender"].ToString()!,
                    Class = r["ClassName"].ToString()!,
                    ClassId = r["ClassID"] == DBNull.Value ? null : Convert.ToInt32(r["ClassID"])
                });
            }
            return list;
        }

        // Used by the network server to answer client requests
        public static StudentInfo? GetById(string id)
        {
            foreach (StudentInfo s in GetAll())
            {
                if (s.ID == id)
                    return s;
            }

            return null;
        }

        public static bool Exists(string id) =>
            Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Students WHERE StudentID=@id",
                Db.P("@id", id))) > 0;

        public static int Count() => Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Students"));

        public static int CountByGender(string gender) =>
            Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Students WHERE Gender=@g",
                Db.P("@g", gender)));

        public static void Add(StudentInfo s) =>
            Db.Execute(
                @"INSERT INTO Students(StudentID, Name, Phone, Address, BirthDate, Gender, ClassID)
                  VALUES(@id, @n, @p, @a, @b, @g, @c)",
                Db.P("@id", s.ID), Db.P("@n", s.Name), Db.P("@p", s.Phone),
                Db.P("@a", s.Address), Db.P("@b", DateTime.Parse(s.Birth)),
                Db.P("@g", s.Gender), Db.P("@c", s.ClassId));

        public static void Update(StudentInfo s) =>
            Db.Execute(
                @"UPDATE Students SET Name=@n, Phone=@p, Address=@a, BirthDate=@b,
                  Gender=@g, ClassID=@c WHERE StudentID=@id",
                Db.P("@id", s.ID), Db.P("@n", s.Name), Db.P("@p", s.Phone),
                Db.P("@a", s.Address), Db.P("@b", DateTime.Parse(s.Birth)),
                Db.P("@g", s.Gender), Db.P("@c", s.ClassId));

        public static void Delete(string id) =>
            Db.Execute("DELETE FROM Students WHERE StudentID=@id", Db.P("@id", id));
    }
}
