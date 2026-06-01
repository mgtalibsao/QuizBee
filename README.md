# Quiz Bee Live

Quiz Bee Live is a mobile-friendly, Kahoot-inspired live quiz application for an
on-site or remote event. Hosts manage quizzes in a browser. Guests join with a
game PIN or QR code from any phone browser using Wi-Fi or mobile data.

The application server is the only component that connects to Microsoft SQL
Server. Guests never connect to SQL Server and the SQL port must not be exposed
to the internet.

## Features

- Host sign-in with hashed passwords and role-based authorization
- Quiz creation, editing, archiving, and live launch
- Standard and Guess the Image multiple-choice questions
- SignalR lobby, question state, countdown, answer receipt, leaderboard, and podium
- Manual, automatic, or hidden fastest-answer announcements with optional top-three reveal
- Dedicated projector display at `/display/{pin}` with live QR code, question, results, and podium
- Per-quiz cumulative scoreboard controls with end-of-quiz-only ranking lock
- Speed-based scoring with one accepted answer per player per question
- Duplicate nickname protection, late joining, join lock, and reconnect tokens
- Local image storage with generated filenames and upload validation
- Public join URL and locally generated QR code
- k6 script for 200 simultaneous guest connections

## Prerequisites

- Windows 10/11 or Windows Server
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Microsoft SQL Server Express or a full SQL Server instance
- `sqlcmd` for the setup command
- [k6](https://grafana.com/docs/k6/latest/set-up/install-k6/) for load testing
- [cloudflared](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/downloads/)
  when publishing through Cloudflare Tunnel

The default development connection string uses `.\SQLEXPRESS`:

```text
Server=.\SQLEXPRESS;Database=QuizBeeDb;Integrated Security=True;TrustServerCertificate=True;MultipleActiveResultSets=True
```

`Integrated Security=True` is SQL Server Windows Authentication. The Windows
account running the web application must have access to `QuizBeeDb`.

## Local Setup

1. Create the SQL Server database:

   ```powershell
   sqlcmd -b -S .\SQLEXPRESS -E -C -i .\scripts\setup-database.sql
   ```

   Run this command under a Windows identity with permission to create a
   database, or ask a SQL Server administrator to run it.

2. Set a one-time initial administrator account. Use a password with at least
   12 characters:

   ```powershell
   $env:QUIZBEE_SEED_ADMIN_USERNAME = "admin"
   $env:QUIZBEE_SEED_ADMIN_PASSWORD = "replace-with-a-long-password"
   ```

   A password shorter than 12 characters is rejected by default. For a local
   test account only, explicitly allow a weak bootstrap password:

   ```powershell
   $env:QUIZBEE_SEED_ADMIN_USERNAME = "admin"
   $env:QUIZBEE_SEED_ADMIN_PASSWORD = "admin"
   $env:QUIZBEE_ALLOW_WEAK_SEED_PASSWORD = "true"
   ```

   Do not expose the site publicly until this password has been replaced.

3. Restore and run the application:

   ```powershell
   dotnet restore .\QuizBee.sln
   .\scripts\start-lan.ps1
   ```

Development configuration sets `Database:Initialize` to `true`, so Entity
Framework creates the schema and unique indexes on first launch. The initial
administrator is created only when the user table is empty. Remove the seed
password environment variable after first launch.

If `QuizBeeDb` was created before the fastest-answer feature was added, apply
the additive schema upgrade once. It preserves existing quizzes and sessions:

```powershell
sqlcmd -b -S .\SQLEXPRESS -E -C -i .\scripts\upgrade-top3-fastest.sql
sqlcmd -b -S .\SQLEXPRESS -E -C -i .\scripts\upgrade-answer-option-archive.sql
sqlcmd -b -S .\SQLEXPRESS -E -C -i .\scripts\upgrade-auto-advance.sql
```

4. Open the URL shown in the console, sign in through `/account/login`,
   create a quiz, and launch it.

For same-network rehearsals, `start-lan.ps1` detects the current LAN IP address
and sets `GuestAccess__BaseUrl` before starting the server. Lobby links and QR
codes use this value even when the host dashboard is opened through
`localhost`. Pass `-LanIp` explicitly only when the computer has multiple
active network adapters:

```powershell
.\scripts\start-lan.ps1 -LanIp "192.168.1.25"
```

## Guest Access

Guests only need the public HTTPS URL:

1. The host launches a quiz.
2. The lobby displays a six-digit PIN and QR code.
3. A guest scans the QR code or opens the public URL on a phone.
4. The guest enters the PIN and a nickname.

Guests can use their own mobile-data connection. They do not need to be on the
same Wi-Fi network as the quiz server when the HTTPS web application is
published publicly.

## Public Hosting

### Recommended Live Event Setup

For an actual event with more than 100 guests:

1. Run Quiz Bee Live and SQL Server on a reliable Windows computer or Windows
   Server. Use a wired internet connection, backup internet, and backup power.
2. Keep SQL Server private. Do not open TCP port `1433` in the router or firewall.
3. Add your domain to Cloudflare and create a
   [remotely managed tunnel](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/get-started/create-remote-tunnel/).
4. Map a hostname such as `quiz.example.com` to the local web address, for
   example `http://localhost:5000`.
5. Install `cloudflared` as a Windows service using the command Cloudflare shows
   for the tunnel.
6. Set `ASPNETCORE_ENVIRONMENT=Production`,
   `Database__Initialize=true`, and the seed administrator variables for the
   first run. After the schema and initial administrator exist, set
   `Database__Initialize=false` and remove the seed password.
7. Rehearse the complete quiz and run the load test before the event.

Set `GuestAccess__BaseUrl=https://quiz.example.com` in the production
environment so the displayed lobby link and QR code use the public HTTPS
hostname.

Cloudflare Tunnel forwards public HTTPS and WebSocket traffic to the local web
application without exposing SQL Server. ASP.NET Core trusts forwarded headers
so generated QR URLs use the external HTTPS scheme.

### Temporary Free URL for Rehearsals

For a rehearsal without a domain, install `cloudflared` and run:

```powershell
winget install --id Cloudflare.cloudflared --exact
.\scripts\start-quick-tunnel.ps1
```

The helper also detects a portable executable stored at
`%LOCALAPPDATA%\QuizBee\cloudflared.exe` or `.tools\cloudflared.exe`. The
workspace `.tools` folder is ignored by Git.

Before running a public tunnel, sign in locally and use **Password** in the
header to replace any bootstrap password with a password containing at least
12 characters.

The script starts the app, prints the generated `trycloudflare.com` HTTPS URL,
and configures QR codes to use it. This is a testing-only option. Cloudflare
documents that Quick Tunnels have no uptime guarantee and a limit of 200
concurrent in-flight requests. Do not depend on a Quick Tunnel for the actual
event.

### Why the Complete App Does Not Belong on Vercel

Vercel is a good fit for a separate static or Next.js frontend, but not for this
complete application. Quiz Bee Live currently depends on a persistent ASP.NET
Core server, SignalR WebSockets, SQL Server Windows Authentication, and local
uploaded-image storage. Keep the backend on the Windows host and use Cloudflare
Tunnel for public access. A future Vercel frontend would still need this
persistent backend and a separate persistent image store.

### IIS Alternative

To host on IIS:

1. Install the [.NET Hosting Bundle](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/hosting-bundle?view=aspnetcore-8.0).
2. Publish the application:

   ```powershell
   dotnet publish .\QuizBee.Web -c Release -o C:\QuizBee\publish
   ```

3. Create an IIS site pointing to `C:\QuizBee\publish`.
4. Run the IIS application pool under a Windows service account that has access
   to `QuizBeeDb`.
5. Configure HTTPS directly in IIS or publish the IIS site through Cloudflare Tunnel.

## Verification

Run the automated service tests:

```powershell
dotnet test .\QuizBee.sln
```

The tests cover scoring, case-insensitive duplicate nickname rejection,
duplicate-answer rejection, reconnection, image questions, state transitions,
fastest-answer reveal modes, deterministic top-three ordering, hidden public
payloads, scoreboard locks, leaderboard results, and the final podium.

Run a 200-player rehearsal after launching a quiz. Install k6, leave the game in
the lobby, and use the displayed PIN:

```powershell
$env:BASE_URL = "https://quiz.example.com"
$env:PIN = "123456"
k6 run .\scripts\load-test.js
```

To submit simulated answers, start the first question, inspect its answer option
ID in the browser network payload, and provide `OPTION_ID`:

```powershell
$env:OPTION_ID = "1"
k6 run .\scripts\load-test.js
```

The script defaults to 200 virtual users and 200 iterations. Override `VUS` and
`ITERATIONS` to test a larger event.

## Security Notes

- Keep credentials and `appsettings.Production.json` outside source control.
- Restrict SQL Server access to the application server.
- Use a dedicated Windows service identity for production SQL access.
- Use HTTPS for every public guest connection.
- Uploaded images are limited to 5 MB and accepted only when their JPG, PNG,
  WEBP, or GIF signatures match their declared type.
- SignalR join and answer invocations are rate limited per connection.

## References

- [SQL Server Windows Authentication](https://learn.microsoft.com/en-us/sql/connect/ado-net/sql/authentication-sql-server?view=sql-server-ver17)
- [ASP.NET Core SignalR scaling](https://learn.microsoft.com/en-us/aspnet/core/signalr/scale?view=aspnetcore-8.0)
- [Cloudflare Quick Tunnels](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/do-more-with-tunnels/trycloudflare/)
- [Cloudflare WebSockets](https://developers.cloudflare.com/network/websockets/)
#   Q u i z B e e  
 