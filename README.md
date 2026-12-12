# School Management System

**Course:** CS312 – Modern Development Tools (Final Integrated Project)
**Group:** Group 33

---

## A. Problem Definition & Requirements

### Project Name
School Management System

### Project Description
A Windows Forms desktop application (C#, .NET 8) backed by SQL Server that manages the daily data of a school: students, teachers, classes, attendance and system users. It includes a dashboard with charts, a reports screen that runs heavy work in the background, and a TCP client/server module that lets student/reception client applications query the server and send requests to the administrator.

### Problem Definition
Many small schools keep student, teacher and attendance records on paper or in separate spreadsheets. This causes duplicated and inconsistent data, slow searching, no quick statistics, and no easy way for students or reception staff to ask for information or submit requests. The project replaces this with one database-driven application that stores data in a single place, validates it, reports on it, and exposes part of it over the network.

### Project Objectives
- Store and manage students, teachers, classes, attendance and users in one SQL Server database.
- Provide full CRUD operations with input validation, search and filtering.
- Record daily attendance safely using database transactions.
- Show statistics and charts (dashboard and reports) that help the administration.
- Keep the user interface responsive during long operations using multithreading and async programming.
- Allow remote client applications to query student data and submit requests over TCP, and let the administrator reply or broadcast announcements.
- Protect access with login, roles and hashed passwords.

### Target Users & Main Actors
| Actor | Description |
|---|---|
| **Administrator** | Logs in to the main application. Manages students, teachers, classes, attendance and users; views the dashboard and reports; runs the TCP server; answers student requests and sends announcements. |
| **Teacher (user role)** | Logs in with a limited role. Teacher management and user administration are not available to this role. |
| **Student / Reception (TCP client)** | Uses the separate Client application to look up student information and attendance, send requests, and receive replies and announcements. |

### Main Functional Requirements
1. **Authentication:** login with username and password; roles `Admin` and `Teacher`; passwords stored as PBKDF2 hash + salt.
2. **Students:** add, update, delete, list and search students (ID, name, phone, address, birth date, gender, class).
3. **Teachers:** add, update, delete and view teachers with details and photo.
4. **Classes:** add, update, delete and search classes; assign a teacher to a class.
5. **Attendance:** mark each student Present / Absent for a selected date and save all marks in one database transaction.
6. **Users:** manage system accounts (admin only).
7. **Dashboard:** show total counts and attendance statistics with charts drawn using GDI+.
8. **Reports:** attendance statistics per class for a date range; export students to a CSV file.
9. **Network:** TCP server in the main app; multiple clients can connect, query data, send requests; the administrator approves / rejects requests and broadcasts announcements.
10. **Reliability:** validation of inputs and handling of database, file and network errors without crashing the application.

---

## B. Technical Documentation

### Main Project Modules & Features
| Module | Files | Features |
|---|---|---|
| Login & Security | `LoginForm`, `UserData` | Login, role check, PBKDF2 password hashing |
| Dashboard | `DashboardForm` | Counters, bar chart and pie chart drawn with GDI+, loaded asynchronously, role-based menu |
| Students | `frmStudent`, `StudentData` | CRUD, validation, search, DataGridView |
| Teachers | `TeacherManagement`, `TeacherDetailsForm`, `TeacherData` | CRUD, photo upload, details view |
| Classes | `Classesform`, `ClassData` | CRUD, teacher lookup (ComboBox binding), search/filter |
| Attendance | `AttendanceForm`, `AttendanceData` | Mark by date, search, bulk mark, **transactional save** |
| Users | `frmUser`, `UserData` | Create / edit / delete accounts, role assignment |
| Reports | `ReportsForm` | Async attendance statistics, CSV export on a worker thread, progress and cancel |
| Database layer | `Data/Db.cs`, `Database/SchoolManagementDB.sql` | ADO.NET helpers, automatic database creation |
| TCP Server | `ServerForm`, `Network/StudentNetServer.cs`, `Network/NetProtocol.cs` | Multi-client server, requests, broadcast, request approval |
| TCP Client | `SchoolManagementSystem.Client` | Connect, query student/attendance, send requests, receive notifications |

### Technologies Used
- C# and .NET 8 (`net8.0-windows`)
- Windows Forms (GUI, controls, event handling, GDI+ drawing)
- SQL Server / LocalDB with ADO.NET (`Microsoft.Data.SqlClient` 5.2.2)
- `System.Net.Sockets` (`TcpListener`, `TcpClient`, `NetworkStream`)
- `Task`, `async/await`, `Thread`, `CancellationToken`, `lock`, `SemaphoreSlim`
- Visual Studio 2022 or later, Git / GitHub

### Build & Run Instructions
**Requirements:** Windows, Visual Studio with the ".NET desktop development" workload (includes SQL Server LocalDB), and the .NET 8 SDK.

1. Clone the repository.
2. Open `SchoolManagementSystem.slnx` in Visual Studio.
3. Build the solution (NuGet restores `Microsoft.Data.SqlClient` automatically).
4. Set `SchoolManagementSystem` as the startup project and press **F5**.
5. Log in with **username `admin` / password `1234`**.

### Database Setup Instructions
**Automatic (default):** on first run `Db.Initialize()` creates the database `SchoolManagementDB`, all tables and the default admin account. No manual step is needed.

**Manual (optional):** run `Database/SchoolManagementDB.sql` in SQL Server Management Studio or Visual Studio SQL Server Object Explorer. The default admin is created by the application on first run, because passwords are stored as hash + salt.

**Connection string:** defined in `SchoolManagementSystem/Data/Db.cs`.
- Default server: `(localdb)\MSSQLLocalDB` with Windows authentication.
- For SQL Server Express change the `Server` constant to `.\SQLEXPRESS`.

**Tables:** `Users`, `Teachers`, `Classes`, `Students`, `Attendance`, `StudentRequests`.

### Server Startup Instructions
1. Run the main application and log in as `admin`.
2. Click **Network Server** in the sidebar.
3. Keep the default port **5000** (or choose another) and click **Start Server**.
4. The log shows `Server started. Listening on port 5000.`

### Client Connection Instructions
1. Start the client: in Visual Studio right-click `SchoolManagementSystem.Client` → Debug → Start New Instance (repeat to test several clients), or run `SchoolManagementSystem.Client.exe` from `bin/Debug/net8.0-windows`.
2. Enter a client name, keep the IP **127.0.0.1** and port **5000**, then click **Connect**.
3. Use *Get student info*, *Get attendance* (with an existing student ID), *Send request* and *Ping*.
4. On the server window: type an announcement and click **Broadcast to all**, or select a request, write a reply and click **Approve** / **Reject**. The client receives the decision immediately.

### Required IP Address & Port Configuration
| Setting | Value |
|---|---|
| Server listens on | All network interfaces (`IPAddress.Any`) |
| Default port | `5000` (changeable in the server window) |
| Client on the same PC | `127.0.0.1` : `5000` |
| Client on another PC | the server PC's IPv4 address (run `ipconfig`) : `5000` |

If the client runs on another computer, allow the port in Windows Defender Firewall (inbound rule for TCP port 5000). If the port is already used, the server shows an error and another port can be selected.

### Description of Multithreading & Asynchronous Programming Features
- **Reports screen – Attendance statistics:** `Task.Run` with `async/await`; one task per class (maximum 2 at the same time); results collected in a shared list protected by `lock`; progress reported via `IProgress<T>` to a `ProgressBar`; **Cancel** button using `CancellationTokenSource`; `try/catch/finally` restores the UI after completion, cancel or failure.
- **Reports screen – Export students to CSV:** runs on a dedicated worker `Thread` with a cancellation token; UI updates use `InvokeRequired` / `BeginInvoke`; the partial file is deleted if the export is cancelled.
- **Dashboard:** statistics are loaded with `await Task.Run(...)` so the window never freezes.
- **Server:** each client is handled by its own `Task`; database calls inside request handling run through `Task.Run`.
- The "delay" boxes in the Reports screen only slow the work down so progress and cancellation can be demonstrated.

### Description of Network Application Features
- Server: `TcpListener` + `AcceptTcpClientAsync`, one task per client, continuous asynchronous receive loop.
- Client: `TcpClient` + `ConnectAsync`, `NetworkStream` with `ReadAsync` / `WriteAsync`, background receive loop.
- Messages are UTF-8 text with fields separated by `|`, sent with a 4-byte length prefix (message framing), so partial or merged TCP reads are handled correctly.
- The connected-clients list is protected by `lock`; a per-client `SemaphoreSlim` prevents two tasks writing to the same stream at once.
- Requests are answered from the database; student requests are stored in `StudentRequests` and the administrator's decision is pushed back to the client.
- Broadcast announcements to all connected clients.
- Graceful handling of: server not running, port already in use, client disconnect, server stop / restart, `SocketException`, `IOException`.

#### Protocol
| Client → Server | Server → Client |
|---|---|
| `HELLO\|name` | `WELCOME\|text`, `OK\|text` |
| `GET_STUDENT\|id` | `STUDENT\|id\|name\|class\|gender\|phone` |
| `GET_ATTENDANCE\|id` | `ATTENDANCE\|id\|presentDays\|absentDays` |
| `REQUEST\|id\|text` | `ACK\|requestId\|text`, later `REQUEST_UPDATE\|id\|status\|reply` |
| `PING` | `PONG\|time` |
| | `BROADCAST\|text`, `SHUTDOWN\|text`, `ERROR\|text` |

---

## Solution Structure
```
SchoolManagementSystem.slnx
├── SchoolManagementSystem/          Main application (admin) + TCP server + reports
│   ├── Data/Db.cs                   ADO.NET helper and database initialisation
│   ├── Network/                     NetProtocol.cs, StudentNetServer.cs
│   └── *Form.cs, *Data.cs           Forms and data-access classes
├── SchoolManagementSystem.Client/   TCP client application
├── Database/SchoolManagementDB.sql  SQL script (schema)
└── README.md
```

## Default Account
| Username | Password | Role |
|---|---|---|
| `admin` | `1234` | Admin |
