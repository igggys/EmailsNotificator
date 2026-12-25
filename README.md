# EmailsNotificator

The service accepts email sending requests from other services, stores them in MS SQL Server and sends them in the background over SMTP. Failed deliveries are retried.

.NET 10, C# 14, EF Core, MailKit, Serilog, Swagger.

## Structure (DDD)

| Project | Contents |
|---|---|
| `Domain` | The `EmailMessage` aggregate (rules, statuses, retries), value objects, the repository interface. No external dependencies |
| `Options` | Settings models for `appsettings.json` and their validation |
| `Application` | Use cases: `QueueEmailHandler` (accept an email), `DeliverEmailHandler` (a single delivery attempt) |
| `Infrastructure` | EF Core and migrations, SMTP, the `EmailDeliveryWorker` background service |
| `Presentation` | API request and response models |
| `Api` | Controllers, authorization, Swagger |

## Running

The .NET 10 SDK is required. Open `EmailsNotificator.slnx` or run:

```powershell
dotnet run --project src/EmailsNotificator.Api --launch-profile http
```

Swagger: http://localhost:5180/swagger. In Development the `EmailsNotificatorDb` database is created automatically on startup.

To sign in to Swagger, click **Authorize**, enter `demo-service` and the secret from `src/EmailsNotificator.Api/EmailsNotificator.Api.http`, and select the scopes. This client and the signing key in `appsettings.Development.json` are public samples: never use them outside local development.

### Database connection

By default Development connects to `localhost\SQLEXPRESS` with Windows authentication. For another server or a SQL login, set the connection string in user-secrets rather than in `appsettings`:

```powershell
dotnet user-secrets set "ConnectionStrings:EmailsDb" "Server=<server>;Database=EmailsNotificatorDb;User Id=<login>;Password=<password>;TrustServerCertificate=True" --project src/EmailsNotificator.Api
```

For production, create a separate login with access to this database only instead of using `sa`.

### SMTP

In Development the service is configured for the Gmail server; the account and its app password are missing (see below). Without them emails are accepted, but end up with the `Failed` status after all attempts. For another server, override `Smtp:Host`, `Smtp:Port`, `Smtp:Security` (`None`, `StartTls`, `SslOnConnect`), `Smtp:Username`, `Smtp:FromAddress` and `Smtp:Password`. Keep the password in user-secrets or in the `Smtp__Password` variable, not in `appsettings`.

#### Gmail

An app password is required (https://myaccount.google.com/apppasswords); it is available when 2-Step Verification is enabled. Gmail does not accept the regular account password.

```powershell
dotnet user-secrets set "Smtp:Username" "<address>@gmail.com" --project src/EmailsNotificator.Api
dotnet user-secrets set "Smtp:FromAddress" "<address>@gmail.com" --project src/EmailsNotificator.Api
dotnet user-secrets set "Smtp:Password" "<app password without spaces>" --project src/EmailsNotificator.Api
```

User-secrets are read only in Development. Gmail limits the number of emails per day and the email size (25 MB including encoding, which is about 18 MB of files).

## API

| Method | Purpose | Scope |
|---|---|---|
| `POST /api/v1/emails` | Accept an email, `multipart/form-data`, files are optional | `emails.send` |
| `GET /api/v1/emails/{id}` | Status and attempt history | `emails.read` |

The calling service sends its `ClientId` and secret with every request in the standard `Authorization: Basic` header; one request is enough to send an email. Example (repeat the field for several recipients or files):

```powershell
curl.exe http://localhost:5180/api/v1/emails -u "<ClientId>:<secret>" -F "To=user@example.com" -F "Subject=Report" -F "Body=The file is attached" -F "Attachments=@report.pdf;type=application/pdf"
```

- Errors: `400` invalid data, `401` missing or wrong credentials, `403` the scope is not granted to the service.
- A `202` response means "accepted", not "delivered". Statuses: `Pending`, `Processing`, `Sent`, `Failed`.
- `Sent` means that the SMTP server has accepted the email. The service does not track later bounces.
- A service can see only its own emails.
- The `Idempotency-Key` header protects against duplicates if the calling service repeats a request.
- Limits: up to 100 recipients, 20 files, 20 MB of attachments in total, 20 retries.

## Retries

`maxRetries` is the number of retries **after** the first attempt: with `maxRetries = 3` there are up to 4 attempts in total. If the field is omitted, `EmailDelivery:DefaultMaxRetries` (3) is used. The delay starts at `InitialRetryDelay` (1 minute, 10 seconds in Development) and doubles up to `MaxRetryDelay` (1 hour).

Several instances can run at once: each email is taken by only one of them. If an instance crashes while sending, the attempt resumes after `AttemptLease`. The guarantee is "at least once": if a crash happens between the SMTP server accepting the email and the database being updated, the email may be sent again with the same `Message-ID`.

## Health checks

No credentials are required; the response is JSON. Code `200` means everything is fine or `Degraded`, `503` means `Unhealthy`.

| Address | What it checks | Purpose |
|---|---|---|
| `GET /health/live` | The process responds | Restarting a hung service |
| `GET /health/ready` | Database | Whether to route requests to the instance |
| `GET /health` | Database, SMTP, CPU, memory, disks | Monitoring |

An unavailable SMTP server gives `Degraded` rather than `Unhealthy`: emails are accepted and wait to be sent. Only the SMTP connection is checked, not the login and password. Each check is limited to 5 seconds.

CPU, memory and disks give `Degraded` if the CPU load is above `ResourceHealth:MaxCpuUsedPercent` (90%), more than `ResourceHealth:MaxMemoryUsedPercent` (90%) of the machine's memory is used, or any local disk has less than `ResourceHealth:MinDiskFreePercent` (10%) free. The CPU load is averaged over one second, so `/health` takes at least a second to respond, and a short spike may briefly give `Degraded`. The machine running the service is checked, not the database server. These figures are visible in `/health` without credentials: if the address is accessible from outside, restrict it at the network level.

Status and history page: `/health-ui` (HealthChecks UI). It polls `/health` every 30 seconds and keeps the history in memory until a restart. The polled addresses are set in the `HealthChecksUI` section, where other services can be added too. The page is open without credentials, so it is disabled outside Development (`HealthUi:Enabled`); if you enable it, restrict it at the network level.

## Logs

Serilog writes to the console and to `logs/emails-notificator-YYYYMMDD.log` files (a new file every day or after 100 MB; the last 14 files are kept). Levels and outputs are configured in the `Serilog` section of `appsettings.json`.

Only errors are logged (`MinimumLevel:Default` = `Error`): an email not delivered after all attempts, 5xx responses, internal failures. Failed attempts that will be retried are visible in `GET /api/v1/emails/{id}`. To see both requests and deliveries, temporarily set the level to `Information`.

EF Core's own messages are disabled: it also logs expected `Idempotency-Key` conflicts as errors. Real database failures still reach the log, because the service records them itself.

The path is relative to the working directory of the process. On a server, set an absolute one: `Serilog__WriteTo__File__Args__path`.

Email texts, attachments and secrets are not logged. SMTP server error responses are logged and may contain the recipient's address.

## Adding a client service

Generate a secret and its hash:

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); $s = [Convert]::ToBase64String($b); $h = [Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($s)); "Secret: $s"; "Hash: " + (($h | ForEach-Object { $_.ToString('x2') }) -join '')
```

Add the hash to `ServiceAuth:Clients` together with `ClientId` and `Scopes`, and give the secret to the service.

## Production

- Set `ConnectionStrings__EmailsDb`, the clients (`ServiceAuth__Clients__*`) and `Smtp__*`. The service does not start without the required settings.
- Swagger, the status page and automatic migration are disabled (`Swagger:Enabled`, `HealthUi:Enabled`, `Database:MigrateOnStartup`). Apply migrations as a separate step before startup: automatic migration may fail when several instances start for the first time simultaneously.
- Call the service over HTTPS only: the secret is sent with every request.

```powershell
dotnet ef database update --context EmailsDbContext --project src/EmailsNotificator.Infrastructure --startup-project src/EmailsNotificator.Api
```

## Deployment (GitHub Actions)

`.github/workflows/deploy.yml` builds the solution and runs the tests on every push and pull request to `main`. After a push to `main` (or a manual run) it also applies the migrations, uploads the service to MonsterASP.NET with Web Deploy and waits for `/health/ready`. The site is stopped during the upload; the `logs` folder on the server is kept, other files that are not part of the application are deleted.

1. In the hosting control panel: **Websites → site → Deploy**, enable **WebDeploy**. In the database settings, enable **Remote access**: the migrations are applied from GitHub.
2. In **Scripting → Environment variables** of the site, add:

| Variable | Value |
|---|---|
| `ConnectionStrings__EmailsDb` | The **Local access** connection string from the control panel |
| `ServiceAuth__Clients__0__ClientId` | Name of the calling service |
| `ServiceAuth__Clients__0__SecretHash` | Hash of its secret (see "Adding a client service") |
| `ServiceAuth__Clients__0__Scopes__0` | `emails.send` |
| `ServiceAuth__Clients__0__Scopes__1` | `emails.read` |
| `Smtp__Username`, `Smtp__FromAddress` | Gmail address |
| `Smtp__Password` | App password without spaces |

3. In the GitHub repository, **Settings → Secrets and variables → Actions**:

| Kind | Name | Value |
|---|---|---|
| Secret | `DEPLOY_PASSWORD` | Web Deploy password |
| Secret | `DATABASE_CONNECTION_STRING` | The **Remote access** connection string |
| Variable | `DEPLOY_SITE` | Site ID, `siteXXXXX` |
| Variable | `DEPLOY_URL` | Public address of the site without a trailing slash, for example `https://name.tryasp.net` |

Add the variables last: deployment is skipped until both are set. Then start the workflow: **Actions → Build and deploy → Run workflow**.

On the Free plan the site is stopped after 3 hours without requests, and queued emails wait until the next request. Either let a monitoring service call `/health/live` regularly or use AlwaysRunning (Premium).

## Tests

```powershell
dotnet test EmailsNotificator.slnx
```

The tests need neither a database nor an SMTP server: the API runs in memory with an in-memory store, and SMTP is checked against a small server inside the tests.
