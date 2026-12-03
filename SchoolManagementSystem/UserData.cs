using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Security.Cryptography;

namespace SchoolManagementSystem
{
    public class UserAccount
    {
        public string Id { get; set; } = "";
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public byte[] PasswordSalt { get; set; } = Array.Empty<byte>();
        public byte[] PasswordHash { get; set; } = Array.Empty<byte>();
    }

    // Database access for the Users table (passwords are stored as PBKDF2 hash + salt).
    public static class UserData
    {
        private static byte[] Hash(string password, byte[] salt) =>
            Rfc2898DeriveBytes.Pbkdf2(password, salt, 100000, HashAlgorithmName.SHA256, 32);

        private static UserAccount Map(DataRow r) => new UserAccount
        {
            Id = r["UserID"].ToString()!,
            Username = r["Username"].ToString()!,
            FullName = r["FullName"].ToString()!,
            Role = r["Role"].ToString()!,
            PasswordSalt = (byte[])r["PasswordSalt"],
            PasswordHash = (byte[])r["PasswordHash"]
        };

        public static List<UserAccount> GetAll()
        {
            var list = new List<UserAccount>();
            foreach (DataRow r in Db.GetTable("SELECT * FROM Users ORDER BY UserID").Rows)
                list.Add(Map(r));
            return list;
        }

        public static UserAccount? FindByUsername(string username)
        {
            var t = Db.GetTable("SELECT * FROM Users WHERE Username = @u",
                Db.P("@u", username));
            return t.Rows.Count == 0 ? null : Map(t.Rows[0]);
        }

        public static int Count() =>
            Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Users"));

        public static int AdminCount() =>
            Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Users WHERE Role = 'Admin'"));

        public static bool IdExists(string id) =>
            Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM Users WHERE UserID = @id",
                Db.P("@id", id))) > 0;

        public static bool UsernameExists(string username, string? exceptId = null) =>
            Convert.ToInt32(Db.Scalar(
                "SELECT COUNT(*) FROM Users WHERE Username = @u AND (@id IS NULL OR UserID <> @id)",
                Db.P("@u", username), Db.P("@id", exceptId))) > 0;

        public static void AddUser(string id, string username, string fullName, string role, string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            Db.Execute(
                @"INSERT INTO Users(UserID, Username, FullName, Role, PasswordSalt, PasswordHash)
                  VALUES(@id, @u, @f, @r, @s, @h)",
                Db.P("@id", id), Db.P("@u", username), Db.P("@f", fullName),
                Db.P("@r", role), Db.P("@s", salt), Db.P("@h", Hash(password, salt)));
        }

        public static void UpdateUser(string id, string username, string fullName, string role, string? newPassword)
        {
            if (string.IsNullOrEmpty(newPassword))
            {
                Db.Execute(
                    "UPDATE Users SET Username=@u, FullName=@f, Role=@r WHERE UserID=@id",
                    Db.P("@u", username), Db.P("@f", fullName), Db.P("@r", role), Db.P("@id", id));
            }
            else
            {
                byte[] salt = RandomNumberGenerator.GetBytes(16);
                Db.Execute(
                    @"UPDATE Users SET Username=@u, FullName=@f, Role=@r,
                      PasswordSalt=@s, PasswordHash=@h WHERE UserID=@id",
                    Db.P("@u", username), Db.P("@f", fullName), Db.P("@r", role),
                    Db.P("@s", salt), Db.P("@h", Hash(newPassword, salt)), Db.P("@id", id));
            }
        }

        public static void DeleteUser(string id) =>
            Db.Execute("DELETE FROM Users WHERE UserID=@id", Db.P("@id", id));

        public static bool VerifyPassword(UserAccount user, string password) =>
            CryptographicOperations.FixedTimeEquals(Hash(password, user.PasswordSalt), user.PasswordHash);
    }
}
