using System.Data;

namespace SchoolManagementSystem
{
    public class TeacherInfo
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Address { get; set; } = "";
        public string Department { get; set; } = "";
        public string PhotoPath { get; set; } = "";
    }

    // Database access for the Teachers table.
    public static class TeacherData
    {
        public static List<TeacherInfo> GetAll()
        {
            var list = new List<TeacherInfo>();
            foreach (DataRow r in Db.GetTable("SELECT * FROM Teachers ORDER BY Name").Rows)
            {
                list.Add(new TeacherInfo
                {
                    Id = Convert.ToInt32(r["TeacherID"]),
                    Name = r["Name"].ToString()!,
                    Phone = r["Phone"].ToString()!,
                    Email = r["Email"].ToString()!,
                    Subject = r["Subject"].ToString()!,
                    Address = r["Address"].ToString()!,
                    Department = r["Department"].ToString()!,
                    PhotoPath = r["PhotoPath"].ToString()!
                });
            }
            return list;
        }

        public static DataTable GetLookup() =>
            Db.GetTable("SELECT TeacherID, Name AS TeacherName FROM Teachers ORDER BY Name");

        public static int Count() => Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Teachers"));

        public static void Add(TeacherInfo t) =>
            Db.Execute(
                @"INSERT INTO Teachers(Name, Phone, Email, Subject, Address, Department, PhotoPath)
                  VALUES(@n, @p, @e, @s, @a, @d, @ph)",
                Db.P("@n", t.Name), Db.P("@p", t.Phone), Db.P("@e", t.Email),
                Db.P("@s", t.Subject), Db.P("@a", t.Address), Db.P("@d", t.Department),
                Db.P("@ph", t.PhotoPath));

        public static void Update(TeacherInfo t) =>
            Db.Execute(
                @"UPDATE Teachers SET Name=@n, Phone=@p, Email=@e, Subject=@s,
                  Address=@a, Department=@d, PhotoPath=@ph WHERE TeacherID=@id",
                Db.P("@n", t.Name), Db.P("@p", t.Phone), Db.P("@e", t.Email),
                Db.P("@s", t.Subject), Db.P("@a", t.Address), Db.P("@d", t.Department),
                Db.P("@ph", t.PhotoPath), Db.P("@id", t.Id));

        public static void Delete(int id) =>
            Db.Execute("DELETE FROM Teachers WHERE TeacherID=@id", Db.P("@id", id));
    }
}
