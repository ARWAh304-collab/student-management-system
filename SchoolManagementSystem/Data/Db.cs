using Microsoft.Data.SqlClient;
using System.Data;

namespace SchoolManagementSystem
{
    // Central ADO.NET helper: connection string, query helpers and database setup.
    public static class Db
    {
        public const string DatabaseName = "SchoolManagementDB";

        // SQL Server LocalDB (installed with Visual Studio). Change the Server value
        // if you use SQL Express, e.g. @".\SQLEXPRESS".
        private const string Server = @"(localdb)\MSSQLLocalDB";

        private static readonly string MasterConnectionString =
            $"Server={Server};Database=master;Trusted_Connection=True;TrustServerCertificate=True;";

        public static readonly string ConnectionString =
            $"Server={Server};Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        public static SqlConnection GetConnection() => new SqlConnection(ConnectionString);

        // Connected mode: SqlCommand + ExecuteNonQuery (INSERT / UPDATE / DELETE)
        public static int Execute(string sql, params SqlParameter[] parameters)
        {
            using var con = GetConnection();
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddRange(parameters);
            con.Open();
            return cmd.ExecuteNonQuery();
        }

        // Connected mode: SqlCommand + ExecuteScalar (COUNT, single value)
        public static object? Scalar(string sql, params SqlParameter[] parameters)
        {
            using var con = GetConnection();
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddRange(parameters);
            con.Open();
            return cmd.ExecuteScalar();
        }

        // Disconnected mode: SqlDataAdapter + DataTable (SELECT for grids)
        public static DataTable GetTable(string sql, params SqlParameter[] parameters)
        {
            var table = new DataTable();
            using var con = GetConnection();
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.AddRange(parameters);
            using var adapter = new SqlDataAdapter(cmd);
            adapter.Fill(table);
            return table;
        }

        public static SqlParameter P(string name, object? value) =>
            new SqlParameter(name, value ?? DBNull.Value);

        // Creates the database, tables and the default admin if they do not exist.
        public static void Initialize()
        {
            using (var con = new SqlConnection(MasterConnectionString))
            using (var cmd = new SqlCommand(
                $"IF DB_ID('{DatabaseName}') IS NULL CREATE DATABASE [{DatabaseName}];", con))
            {
                con.Open();
                cmd.ExecuteNonQuery();
            }

            const string schema = @"
IF OBJECT_ID('dbo.Users','U') IS NULL
CREATE TABLE dbo.Users(
    UserID       NVARCHAR(20)  NOT NULL PRIMARY KEY,
    Username     NVARCHAR(50)  NOT NULL UNIQUE,
    FullName     NVARCHAR(100) NOT NULL,
    Role         NVARCHAR(20)  NOT NULL CHECK (Role IN ('Admin','Teacher')),
    PasswordSalt VARBINARY(16) NOT NULL,
    PasswordHash VARBINARY(32) NOT NULL
);

IF OBJECT_ID('dbo.Teachers','U') IS NULL
CREATE TABLE dbo.Teachers(
    TeacherID  INT IDENTITY(1,1) PRIMARY KEY,
    Name       NVARCHAR(100) NOT NULL,
    Phone      NVARCHAR(20)  NOT NULL,
    Email      NVARCHAR(100) NOT NULL,
    Subject    NVARCHAR(100) NOT NULL,
    Address    NVARCHAR(200) NOT NULL,
    Department NVARCHAR(100) NOT NULL,
    PhotoPath  NVARCHAR(400) NOT NULL DEFAULT ''
);

IF OBJECT_ID('dbo.Classes','U') IS NULL
CREATE TABLE dbo.Classes(
    ClassID    INT IDENTITY(1,1) PRIMARY KEY,
    ClassName  NVARCHAR(100) NOT NULL,
    GradeLevel NVARCHAR(20)  NOT NULL,
    TeacherID  INT NULL,
    CONSTRAINT FK_Classes_Teachers FOREIGN KEY (TeacherID)
        REFERENCES dbo.Teachers(TeacherID) ON DELETE SET NULL
);

IF OBJECT_ID('dbo.Students','U') IS NULL
CREATE TABLE dbo.Students(
    StudentID NVARCHAR(20)  NOT NULL PRIMARY KEY,
    Name      NVARCHAR(100) NOT NULL,
    Phone     NVARCHAR(20)  NULL,
    Address   NVARCHAR(200) NULL,
    BirthDate DATE          NULL,
    Gender    NVARCHAR(10)  NOT NULL,
    ClassID   INT NULL,
    CONSTRAINT FK_Students_Classes FOREIGN KEY (ClassID)
        REFERENCES dbo.Classes(ClassID) ON DELETE SET NULL
);

IF OBJECT_ID('dbo.Attendance','U') IS NULL
CREATE TABLE dbo.Attendance(
    AttendanceID   INT IDENTITY(1,1) PRIMARY KEY,
    StudentID      NVARCHAR(20) NOT NULL,
    AttendanceDate DATE         NOT NULL,
    Status         NVARCHAR(20) NOT NULL CHECK (Status IN ('Present','Absent')),
    CONSTRAINT FK_Attendance_Students FOREIGN KEY (StudentID)
        REFERENCES dbo.Students(StudentID) ON DELETE CASCADE,
    CONSTRAINT UQ_Attendance UNIQUE (StudentID, AttendanceDate)
);

IF OBJECT_ID('dbo.StudentRequests','U') IS NULL
CREATE TABLE dbo.StudentRequests(
    RequestID   INT IDENTITY(1,1) PRIMARY KEY,
    StudentID   NVARCHAR(20)  NOT NULL,
    ClientName  NVARCHAR(50)  NOT NULL,
    RequestText NVARCHAR(500) NOT NULL,
    Status      NVARCHAR(20)  NOT NULL DEFAULT 'Pending'
                CHECK (Status IN ('Pending','Approved','Rejected')),
    AdminReply  NVARCHAR(500) NULL,
    CreatedAt   DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT FK_Requests_Students FOREIGN KEY (StudentID)
        REFERENCES dbo.Students(StudentID) ON DELETE CASCADE
);";
            Execute(schema);

            // Default admin account (admin / 1234)
            if (UserData.Count() == 0)
                UserData.AddUser("1", "admin", "Administrator", "Admin", "1234");
        }
    }
}
