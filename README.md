# School Management System (CS312 - Phase 2: ADO.NET)

C# Windows Forms (.NET 8) application connected to SQL Server using ADO.NET (`Microsoft.Data.SqlClient`).

## Run
1. Install Visual Studio with .NET desktop workload (it includes SQL Server LocalDB).
2. Open `SchoolManagementSystem.slnx` and press F5 (NuGet restores `Microsoft.Data.SqlClient`).
3. On first run the app creates the database `SchoolManagementDB`, all tables and the default admin.
4. Login: `admin` / `1234`

Using SQL Express instead? Change `Server` in `SchoolManagementSystem/Data/Db.cs` to `.\SQLEXPRESS`.
`Database/SchoolManagementDB.sql` has the same schema if you want to create it manually in SSMS.

## Database tables
Users, Teachers, Classes (FK -> Teachers), Students (FK -> Classes), Attendance (FK -> Students, unique per student per day).

## ADO.NET used
- `SqlConnection`, `SqlCommand`, `SqlParameter` (all queries are parameterized)
- `ExecuteNonQuery` (INSERT/UPDATE/DELETE), `ExecuteScalar` (counts)
- `SqlDataAdapter` + `DataTable` (SELECT for grids)
- `SqlTransaction` (saving attendance)
