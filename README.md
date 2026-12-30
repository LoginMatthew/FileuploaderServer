# Fileuploader Server

Source repository [FileuploaderServer](https://github.com/LoginMatthew/FileuploaderServer).

ASP.NET Core 8 Web API shared by the Angular and React clients. MySQL stores accounts and file metadata. The API stores file contents on disk and checks roles and ownership on every protected request.

> **Use at your own risk.** This portfolio project is provided as is, without warranty. Test it in an isolated environment with sample files and accounts. Do not use it for sensitive data or production workloads.

## Companion projects

[Fileuploader Client](https://github.com/LoginMatthew/FileuploaderClient) is the Angular and TypeScript web interface for this API. It provides sign-in, a searchable file library, upload, download, media previews and account management. In local development the client on port 4200 proxies API requests to this server on port 5003.

[Client setup and start commands](https://github.com/LoginMatthew/FileuploaderClient#start-on-windows-10)

[Fileuploader React Client](https://github.com/LoginMatthew/FileuploaderClientReact) is the React and TypeScript interface for the same API. In local development, it runs on port 5173 and forwards API requests to this server on port 5003. Both clients use the same accounts and files.

[FileuploaderServerPython](https://github.com/LoginMatthew/FileuploaderServerPython) is the alternative Python and FastAPI backend. It implements the same API and can reuse the existing database and file storage. Both backends use port 5003 in local development.

## Client previews

Both clients connect to this API. Select a screenshot to open its GitHub repository.

| [Angular client](https://github.com/LoginMatthew/FileuploaderClient) | [React client](https://github.com/LoginMatthew/FileuploaderClientReact) |
| --- | --- |
| [![Angular file overview in light mode](docs/screenshots/angular-overview.webp)](https://github.com/LoginMatthew/FileuploaderClient) | [![React system settings and audit log in dark mode](docs/screenshots/react-settings.webp)](https://github.com/LoginMatthew/FileuploaderClientReact) |

## API preview

![Fileuploader file endpoints in Swagger UI](docs/screenshots/swagger.webp)

## Switch between the backends

[ASP.NET Core backend and startup](https://github.com/LoginMatthew/FileuploaderServer#start-on-windows) ↔ [Python backend and startup](https://github.com/LoginMatthew/FileuploaderServerPython#run-on-windows)

Both implementations expose the same API on port `5003`. Switching is a local stop/start operation. Use the same selected database provider, database and file storage root in both backends to keep using the same accounts and files.

| Direction | Steps |
| --- | --- |
| ASP.NET Core → Python | Stop the .NET process with `Ctrl+C`. From the Python repository, run `.\.venv\Scripts\python.exe -m app`. |
| Python → ASP.NET Core | Stop the Python process with `Ctrl+C`. From the .NET repository, run `dotnet run --project FileUploaderServer`. |

Keep the Angular and React processes running. After starting the selected backend, sign in again if the client needs a new session. Run one backend at a time on port `5003`. These links navigate between repositories; the API does not redirect client requests to a second server. Provider switching between MySQL and SQL Server selects a different dataset and is separate from changing the backend implementation.

## Upgrade and fixes

- Upgraded the API from .NET 6 to .NET 8 and moved to EF Core 8 with a single `AppDbContext`.
- Added versioned MySQL migrations for the existing schema, unique usernames and file ownership. EF Core tooling now creates its context independently of web authentication configuration.
- Moved role and ownership enforcement to the API. Private files are served through authenticated endpoints by file ID. Public registration creates a Guest account.
- Reworked token refresh and sign-out. The API uses a short-lived access token and an HttpOnly session cookie. TLS is required for deployed use.
- Added request and file-size limits, unique storage names and streamed downloads. Uploads and metadata are managed together by the API.
- Added a v2 migration for manual account approval, profile preferences, audit history and administrator settings. Tested the migration on a fresh MariaDB database and on a separate database upgraded from the previous schema. The upgrade preserved an existing account, its password hash and its file ownership.
- Added integration tests for account approval, role visibility, profile updates, administrator access, file permissions, concurrent uploads, quotas, audit entries, session cookie rotation and revocation, and soft deletion and restoration.

## Start on Windows

Use a .NET SDK that can build `net8.0`, the ASP.NET Core 8 runtime, and a MySQL 8 database. The local development API listens on `http://localhost:5003`, and Swagger is available at `http://localhost:5003/swagger`.

Run these commands from this repository in PowerShell. Replace the example MySQL credentials and administrator password with local values.

```powershell
cd FileUploaderServer
$bytes = New-Object byte[] 32
$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$random.GetBytes($bytes)
$random.Dispose()
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes))
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=fileuploader;User ID=fileuploader;Password=replace-me;"
dotnet user-secrets set "Setup:AdminUserName" "demo-admin"
dotnet user-secrets set "Setup:AdminPassword" "replace-with-a-long-password"
dotnet run -- --initialize-database
dotnet user-secrets remove "Setup:AdminPassword"
dotnet user-secrets remove "Setup:AdminUserName"
dotnet run
```

Visual Studio can start the API with F5 after the connection string has been configured. In Development, the API generates a temporary signing key on startup if no key is configured. Set `Jwt:SigningKey` in User Secrets if you want access tokens to survive a restart. EF Core migration commands only require the database connection.

The initialization command applies EF Core migrations and optionally creates the configured administrator. If the administrator already exists, its password remains as configured on the account. The MySQL account used for initialization needs privileges to create or migrate the configured schema.

## Upgrade an existing database

Back up both the MySQL database and the `FileUploaderServer/Resources/Files` folder before running the initialization command against an existing installation. Existing EF migration history is preserved. Initialization refuses Alembic-managed or unowned existing schemas; adopting an old schema without migration ownership requires a separately reviewed baseline procedure. The next migrations enforce unique usernames and attach file records to known accounts by their original uploader name.

The username migration expects names within 100 characters and unique under the case-insensitive `utf8mb4_unicode_ci` collation. Resolve any conflicts before applying it. Existing password hashes remain usable. Existing sessions require signing in again. File records without a matching account retain their visibility settings and can be managed by an administrator. Keep the legacy directory structure when copying old file contents. The v2 migration keeps existing accounts approved and their email addresses can stay empty. New public registrations require an email address and administrator approval.

For an existing EF-managed database, apply the selected provider migrations before starting the API. From the repository root, use the same host initialization command that selects and checks the configured provider:

```powershell
dotnet run --project FileUploaderServer -- --initialize-database
```

The migrations preserve existing records and file contents. Creation and modification dates that were never recorded remain empty. The upload size migration keeps the original defaults of 25 MiB per file and 100 MiB per request. If the API reports that the database needs an update, verify that Visual Studio and the running API use the same `DefaultConnection`, then apply the pending migrations.

Set `FileStorage__RootPath` if the files are stored elsewhere. The default is `Resources/Files` under the API content root. Use a writable data directory outside any publicly served directory.

## API and limits

- `POST /api/User/login` returns a short-lived bearer token and sets an HttpOnly session cookie. `POST /api/Token/refresh` and `POST /api/Token/revoke` use the cookie and take an empty JSON object.
- `GET /api/File` lists files visible to the current account. `GET /api/File/{id}/content` streams a download. Add `preview=true` for supported audio, video and raster images.
- `POST /api/File` accepts multipart fields `files` and `isPrivate`. Optional `name` and `description` apply to a single file. The administrator can set size limits from 1 to 25 MiB per file and from 1 to 100 MiB per request. The total must be at least the per-file limit. Requests accept up to 10 files. Users with upload access can read the current limits from `GET /api/System/upload-limits`.
- The uploader or an administrator can read private files. Uploading requires the User or Administrator role. Self-registration creates a pending Guest account. Administrators can approve accounts and assign roles.
- `GET /api/User/me` and `PUT /api/User/me` manage account preferences. The account directory shows a regular user their own role. Administrators can see roles and pending approvals.
- File and account deletion sets a UTC deletion timestamp. Administrators can list deleted records with `deletedOnly=true` on the corresponding list endpoint. `POST /api/File/{id}/restore` and `POST /api/User/{id}/restore` are administrator-only. File contents stay on disk. A deleted account’s previous session is revoked and its username and email remain reserved.
- Successful sign-ins, file uploads, file and account edits, system settings changes, deletions and restorations appear in the administrator audit log. Technical exceptions use the ASP.NET Core console and debug logs with a trace identifier. The API returns stable error codes for translation and leaves exception details in the server logs.
- User, file and audit lists apply their filters and sort to the full result set before returning a page. The user directory accepts `sortBy=name` for the displayed name. Administrators can also sort by `role`, `status` and `updated`. For files, `sortBy` accepts `name`, `uploader`, `created`, `updated`, `deleted`, `type` or `visibility`. For audit entries, it accepts `time`, `actor`, `action`, `target` or `files`. Use `isDescendingOrder` for direction and `filterNameSearch` for text search. Audit clients can pass repeated `actionMatches` parameters when matching translated action labels.
- `GET /api/System/announcement` returns the announcement to signed-in users. The settings and audit endpoints require an administrator. Hourly and daily quotas count files per account, including files deleted later. A quota of `0` disables that count limit.

Use HTTPS outside local development and serve the frontend and API from the same origin where practical. Provide the connection string and signing key through deployment secrets. If a separate frontend origin is needed, configure exact trusted origins under `Cors:AllowedOrigins`. The browser session cookie expects the frontend and API to be same-site.

The project deliberately targets .NET 8 for the local Windows setup. Its Microsoft support ended on November 10, 2026. Use a supported .NET runtime and a maintained MySQL or MariaDB release before making the API public. See the [Microsoft lifecycle](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) and [MariaDB maintenance policy](https://mariadb.org/about/).

## Testing

Isolated MySQL/MariaDB and SQL Server checks passed; the SQL test database was removed. Persistent demo initialization is separate. Ubuntu and the SQL Server browser matrix have not been verified.

Open `FileUploaderServer.sln` in Visual Studio to work with the API and its separate .NET 8 test project. From the repository root, build and test both projects through the solution:

```powershell
dotnet build FileUploaderServer.sln
dotnet test FileUploaderServer.sln
```

The server unit tests use xUnit (Apache-2.0) and the .NET Test SDK (MIT). The tests for session rotation and exception logging run without a database.

The migration and API tests use the Node.js test runner and a disposable local MariaDB instance. From the repository root in PowerShell, set the MariaDB client path and the local test instance port before running:

```powershell
dotnet build FileUploaderServer
$env:FILEUPLOADER_TEST_DB_CLI = 'C:\path\to\mariadb.exe'
$env:FILEUPLOADER_TEST_DB_PORT = '<test-MariaDB-port>'
$env:FILEUPLOADER_TEST_DB_USER = '<test-user>'
$env:FILEUPLOADER_TEST_ISOLATED = '1'
node Tests/verify-migrations.cjs
```

Set `FILEUPLOADER_TEST_DB_PASSWORD` in the test shell if this database user has a password. If you built in Release, set `FILEUPLOADER_TEST_CONFIGURATION` to `Release` before running the script. The user needs permission to create and drop the two test schemas. The script checks fresh initialization, rejection of an unmanaged schema, upgrade of a synthetic EF baseline, and API behavior. It removes its test schemas and upload directory on completion.

To run just the API integration tests against an isolated test API you already started, configure these values from the repository root:

```powershell
$env:FILEUPLOADER_TEST_URL = 'http://127.0.0.1:15105'
$env:FILEUPLOADER_TEST_ISOLATED = '1'
$env:FILEUPLOADER_TEST_ADMIN = 'demo-test-admin'
$env:FILEUPLOADER_TEST_PASSWORD = '<test-administrator-password>'
node --test Tests/v2-api.test.cjs
```

The test creates temporary accounts and files and changes the test server settings. Use a disposable database and upload directory.

## Roadmap

- Add automated email confirmation alongside the manual approval workflow.

### Final milestone

After the refactoring, feature work and tests are complete, upgrade the API from .NET 8 to .NET 10. Verify the MySQL provider, migrations and compatibility with both clients.

## Configurable database providers

The MySQL/MariaDB adapter uses [Pomelo 8.0.3](https://www.nuget.org/packages/Pomelo.EntityFrameworkCore.MySql/8.0.3) and [MySqlConnector 2.6.2](https://www.nuget.org/packages/MySqlConnector/2.6.2), both under the MIT license. Server version detection requires a reachable database server when the first MySQL context is created.

Both backends now select MySQL/MariaDB or SQL Server through startup configuration. MySQL remains the default. Provider-specific contexts, locks, errors and migrations live in separate modules; the clients keep their existing API.

See [configuration and architecture](docs/database-providers.md) and the [approved architecture plan](docs/database-provider-plan.md).

## Copyright and usage

Copyright (c) 2024-2026 LoginMatthew. All rights reserved.

This repository is published for portfolio and viewing purposes. This notice grants no additional license to copy, modify, distribute, or otherwise reuse LoginMatthew's original work.

Rights under applicable law and [GitHub's Terms of Service](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#5-license-grant-to-other-users), including viewing and forking public repositories on GitHub, remain unaffected. Third-party components and assets remain subject to their respective licenses.

## Shared local SQLEXPRESS demo

The optional `fileuploader_demo_sqlserver` database is shared by both backends. Use the [one-time setup and backend launch commands](docs/sqlserver-demo.md); they preserve the existing MySQL defaults and use a separate shared demo file directory. Run setup under the Windows account used in SSMS, then start only one backend on port `5003`.
