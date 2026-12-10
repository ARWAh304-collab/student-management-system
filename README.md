# School Management System (CS312)

Windows Forms (.NET 8) application for managing students, teachers, classes, attendance and users.
It uses **SQL Server (ADO.NET)** for storage, **multithreading / async** for background work and a
**TCP client/server module** for student requests and administrative notifications.

## Solution structure
| Project | What it is |
|---|---|
| `SchoolManagementSystem` | Main application (admin). Also contains the **TCP Server** (`ServerForm`, `Network/StudentNetServer.cs`) and the **Reports** screen. |
| `SchoolManagementSystem.Client` | **TCP Client** application (student / reception). Can be started several times. |

## Build and run
1. Install Visual Studio with the ".NET desktop development" workload (includes SQL Server LocalDB) and .NET 8.
2. Open `SchoolManagementSystem.slnx` and build (NuGet restores `Microsoft.Data.SqlClient`).
3. Run the main project (F5). Login: `admin` / `1234`.

## Database setup
The application creates the database `SchoolManagementDB` and all tables automatically on first run
(`SchoolManagementSystem/Data/Db.cs` -> `Db.Initialize()`). The same schema is in `Database/SchoolManagementDB.sql`.
The connection uses LocalDB: `(localdb)\MSSQLLocalDB`. For SQL Express change `Server` in `Db.cs` to `.\SQLEXPRESS`.

Tables: Users, Teachers, Classes, Students, Attendance, StudentRequests.

## Network module - how to use it
1. In the main application log in as **admin** and click **Network Server**.
2. Keep the port (default **5000**) and click **Start Server**.
3. Start the client: in Visual Studio right-click `SchoolManagementSystem.Client` -> Debug -> Start New Instance
   (do this twice to test two clients), or run the built `SchoolManagementSystem.Client.exe`.
4. In the client keep **127.0.0.1** and port **5000** (use the server PC's IP address from another computer;
   allow the port in Windows Firewall), type a client name and click **Connect**.
5. Try: Get student info / Get attendance (use an existing student ID), Send request, Ping.
6. In the server window: type an announcement and click **Broadcast to all**; select a request, write a reply and
   click **Approve** / **Reject** - the client that sent it receives the decision.

### Protocol
Messages are UTF-8 text, fields separated by `|`, each message is sent with a 4-byte length prefix (message framing).

| Client -> Server | Server -> Client |
|---|---|
| `HELLO|name` | `WELCOME|..`, `OK|..` |
| `GET_STUDENT|id` | `STUDENT|id|name|class|gender|phone` |
| `GET_ATTENDANCE|id` | `ATTENDANCE|id|presentDays|absentDays` |
| `REQUEST|id|text` | `ACK|requestId|..` then later `REQUEST_UPDATE|id|status|reply` |
| `PING` | `PONG|time` |
| | `BROADCAST|text`, `SHUTDOWN|text`, `ERROR|text` |

## Multithreading and asynchronous programming features
- **Reports** screen (sidebar -> Reports):
  - *Attendance statistics*: `Task.Run` + `async/await`, one task per class (max 2 at the same time),
    results added to a shared list protected with `lock`, `IProgress<T>/Progress<T>` + `ProgressBar`, Cancel button
    (`CancellationTokenSource`), `try/catch/finally`, GUI restored after completion/cancel/failure.
  - *Export students to CSV*: a dedicated worker **Thread**, cancellation token, `InvokeRequired` / `BeginInvoke`
    for thread-safe UI updates, partial file removed when cancelled.
  - The "delay" boxes only slow the work down so progress and cancel can be demonstrated.
- **Dashboard** statistics are loaded with `await Task.Run(...)` so the window never freezes.

## Network application features
- `TcpListener` + `AcceptTcpClientAsync`, one `Task` per client, `TcpClient` + `ConnectAsync`, `NetworkStream` with
  `ReadAsync` / `WriteAsync`, UTF-8 encoding, continuous asynchronous receive loops, message framing.
- Multi-client server; connected clients list protected with `lock`; per-client `SemaphoreSlim` so concurrent writes
  cannot corrupt the stream.
- Request/reply from the database, broadcast announcements, request approval notifications, activity log.
- Validation, enabling/disabling of controls by state, graceful disconnect / server stop / restart / reconnect,
  handling of `SocketException`, `IOException`, port in use, server not running, unexpected disconnects.
