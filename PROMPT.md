You are a Senior C# developer. Create an enterprise solution named EmailsNotificator from scratch: a service that accepts email sending requests from other services, stores them in MS SQL Server and sends them in the background over SMTP. Failed deliveries are retried.

All text in the project (comments, messages, logs, Swagger, tests, README) must be in English. Communicate with me in Russian.

## Technologies
- .NET 10, C# 14, ASP.NET Core with controllers, EF Core 10 (SQL Server), MailKit, Serilog, Swashbuckle, JWT Bearer, AspNetCore.HealthChecks.UI, xUnit, Microsoft.AspNetCore.Mvc.Testing.
- SQL Server: <SQL_SERVER>, database EmailsNotificatorDb, Windows authentication. A database with this name may already exist: check for it and do not change data that is not yours.
- Solution format: .slnx. Shared settings go in Directory.Build.props: nullable, implicit usings, TreatWarningsAsErrors. Package versions go in Directory.Packages.props, with transitive pinning. There must be no packages with known vulnerabilities.
- Add the shared files from the root to the solution in a Solution Items folder.

## Projects (DDD)
src:
- Domain: the aggregate, value objects, the repository interface. No external dependencies.
- Options: all settings models for appsettings.json and their validation. References only Domain and does not depend on MailKit.
- Application: use cases and abstractions. References Domain and Options.
- Infrastructure: EF Core, migrations, SMTP, the background process, health checks. References Application.
- Presentation: all API request and response models. References Application.
- Api: controllers, authorization, Swagger, startup. References Infrastructure and Presentation.

tests:
- EmailsNotificator.Tests.

Project names have the "EmailsNotificator." prefix. Do not expose Application models: use Presentation models for API responses. Do not add unnecessary abstractions or libraries such as MediatR and AutoMapper.

## Domain
The EmailMessage aggregate: Id (GUID v7), ClientId, IdempotencyKey, Subject, Body, IsHtml, MaxRetries, Status, AttemptCount, CreatedAt, SentAt, NextAttemptAt, recipients (To, Cc, Bcc), attachments, attempt history.

Statuses: Pending, Processing, Sent, Failed.

Rules:
- The subject is required, up to 500 characters, without control characters. The body is required. Files are optional.
- At least one To recipient is required, 100 recipients in total at most. Duplicate addresses are removed; To takes priority, then Cc, then Bcc.
- Up to 20 files, up to 20 MB in total. An empty file is rejected; only the file name is kept from a path.
- Idempotency-Key: 1 to 100 characters.
- MaxRetries: 0 to 20, the number of retries AFTER the first attempt. If omitted, the value from the settings is used (3).
- The delay between attempts doubles from the initial value up to the maximum.
- An attempt interrupted by a service crash also counts towards the limit.

A rule violation throws DomainException, and the API returns 400.

## Delivery
- The queue is stored in the database. A BackgroundService selects emails that are due and processes them in parallel batches.
- The service must work safely in several instances: optimistic concurrency with rowversion, the attempt is saved before sending and has a lease period (AttemptLease).
- The guarantee is "at least once"; the Message-ID is the same for all attempts.
- Sending has a timeout. When the service stops, a delivery in progress is allowed to finish.
- A failure on one email does not stop the others.
- If the server rejects at least one recipient, nobody receives the email. An error while closing the connection after a successful send must not cause a retry.
- SMTP login: if the server supports PLAIN, do not try LOGIN. Otherwise Gmail closes the connection and the actual reason (535) is lost.

## Database
- Tables EmailMessages, EmailRecipients, EmailAttachments, EmailDeliveryAttempts; enums are stored as strings.
- Index (Status, NextAttemptAt). Unique index (ClientId, IdempotencyKey) for non-empty keys.
- File contents are loaded only for sending, not when selecting the queue or requesting the status.
- EF Core migrations. They are applied automatically on startup only in Development.

## API
- POST /connect/token: OAuth 2.0 client credentials. Client credentials are passed in the Basic header or in form fields. Errors follow RFC 6749: invalid_client, invalid_scope, unsupported_grant_type.
- POST /api/v1/emails, scope emails.send: the ONLY sending method, multipart/form-data; files are optional and can be selected directly in Swagger. Empty Cc and Bcc are ignored. The response is 202 with the id and a Location header. The optional Idempotency-Key header protects against duplicates, including with concurrent requests.
- GET /api/v1/emails/{id}, scope emails.read: status, recipients, attachments (name, type, size) and attempt history. An email of another service gives 404.
- All errors of the /api/v1/emails methods, including 401, 403, 404, 415 and 500, are returned as ProblemDetails with the application/problem+json type. Internal details are not revealed. Do not put [Produces] on the controller: it replaces the content type of errors.

## Service-to-service authorization
- JWT (HS256) issued by the service itself. The signature, issuer, audience and lifetime are validated.
- Clients are defined in the settings: ClientId, SHA-256 of the secret, list of scopes. The secrets themselves are not stored; comparison is done in constant time.
- By default all endpoints require a token. Exceptions: token issuing, health, and Swagger in Development.
- For development, create a demo-service client and put its secret in an .http file with sample requests.

## Settings
Models and sections: DatabaseOptions (Database), SwaggerOptions (Swagger), HealthUiOptions (HealthUi), ResourceHealthOptions (ResourceHealth), ServiceAuthOptions (ServiceAuth), EmailDeliveryOptions (EmailDelivery), SmtpOptions (Smtp).
- With invalid settings the service does not start and states the reason. AttemptLease must be at least twice SendTimeout.
- EmailDelivery values: DefaultMaxRetries 3, InitialRetryDelay 1 minute (10 seconds in Development), MaxRetryDelay 1 hour, SendTimeout 1 minute, AttemptLease 5 minutes, PollingInterval 5 seconds, BatchSize 20, MaxParallelism 4.
- In Development, mail goes through Gmail: smtp.gmail.com, port 587, StartTls, address <GMAIL_ADDRESS>.
- Do not write passwords and keys to appsettings: use only user-secrets or environment variables. Exception: the sample signing key and the demo client for Development.

## Logs
Serilog to the console and to a file (a new one every day or after 100 MB, keep 14). Only errors by default: an email finally not delivered, 5xx responses, internal failures. Intermediate failures are Warning. Disable EF Core's own noise, but database failures must reach the log. Email texts, attachments, tokens and secrets are not logged. The console uses UTF-8.

## Health checks
- /health/live: the process responds; dependencies are not checked.
- /health/ready: the database.
- /health: the database, SMTP (connection only, no login), CPU, memory, disks.
- An unavailable database gives Unhealthy, 503. SMTP and resource problems give Degraded, 200.
- Thresholds are configurable: CPU 90%, memory 90%, at least 10% free disk space. CPU is measured over one second; show the total load and the share of the service. Support Windows and Linux.
- The /health-ui page (HealthChecks UI, history in memory) is enabled only in Development.
- The endpoints are open without a token; exception texts are not returned.

## Swagger
Enabled only in Development. OAuth2 authorization directly on the page. Descriptions come from the XML comments of Api and Presentation. The examples in the form must produce a working request, not "string".

## Tests
Without a database and without real mail:
- domain: retries, delays, interrupted attempts, field validation;
- handlers: idempotency, sending errors and hangs, competing instances;
- SMTP: against a small server inside the test, including blind carbon copy, a rejected recipient and a rejected login;
- API through WebApplicationFactory with an in-memory store: token, scopes, expired and forged tokens, sending with files, error codes and format.

## README
Structure, running, database connection, Gmail setup (app password), API with a curl example, retries, health, logs, adding a client, production, tests.

## How to work
1. First show a short plan. Ask questions only if you cannot continue without an answer.
2. Keep the code simple and modern. Add comments only where the reason is not obvious.
3. Verify the result in practice: a build without warnings, all tests, running the service, sending to a test SMTP server, retries, two instances at once, selecting a file in Swagger.
4. Use a separate temporary database for checks and delete it afterwards. Do not send real emails.
5. At the end, briefly state what was done, what was verified and what was not.
