-- School Management System - SQL Server script (same schema the app creates automatically)
IF DB_ID('SchoolManagementDB') IS NULL CREATE DATABASE SchoolManagementDB;
GO
USE SchoolManagementDB;
GO

CREATE TABLE dbo.Users(
    UserID       NVARCHAR(20)  NOT NULL PRIMARY KEY,
    Username     NVARCHAR(50)  NOT NULL UNIQUE,
    FullName     NVARCHAR(100) NOT NULL,
    Role         NVARCHAR(20)  NOT NULL CHECK (Role IN ('Admin','Teacher')),
    PasswordSalt VARBINARY(16) NOT NULL,
    PasswordHash VARBINARY(32) NOT NULL
);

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

CREATE TABLE dbo.Classes(
    ClassID    INT IDENTITY(1,1) PRIMARY KEY,
    ClassName  NVARCHAR(100) NOT NULL,
    GradeLevel NVARCHAR(20)  NOT NULL,
    TeacherID  INT NULL,
    CONSTRAINT FK_Classes_Teachers FOREIGN KEY (TeacherID)
        REFERENCES dbo.Teachers(TeacherID) ON DELETE SET NULL
);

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

CREATE TABLE dbo.Attendance(
    AttendanceID   INT IDENTITY(1,1) PRIMARY KEY,
    StudentID      NVARCHAR(20) NOT NULL,
    AttendanceDate DATE         NOT NULL,
    Status         NVARCHAR(20) NOT NULL CHECK (Status IN ('Present','Absent')),
    CONSTRAINT FK_Attendance_Students FOREIGN KEY (StudentID)
        REFERENCES dbo.Students(StudentID) ON DELETE CASCADE,
    CONSTRAINT UQ_Attendance UNIQUE (StudentID, AttendanceDate)
);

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
);
GO
-- The default admin (admin / 1234) is created by the application on first run,
-- because passwords are stored as PBKDF2 hash + salt.
