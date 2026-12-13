# Fileuploader Server

ASP.NET Core 8 Web API for the [Angular client](https://github.com/LoginMatthew/FileuploaderClient). MySQL stores accounts and file metadata. The API stores file contents on disk and checks roles and ownership on every protected request.

## Companion project

[Fileuploader Client](https://github.com/LoginMatthew/FileuploaderClient) is the Angular and TypeScript web interface for this API. It provides sign-in, a searchable file library, upload, download, media previews and account management. In local development the client on port 4200 proxies API requests to this server on port 5003.

[Client setup and start commands](https://github.com/LoginMatthew/FileuploaderClient#start-on-windows-10)

## Upgrade and fixes

- Upgraded the API from .NET 6 to .NET 8 and moved to EF Core 8 with a single `AppDbContext`.
- Added versioned MySQL migrations for the existing schema, unique usernames and file ownership. EF Core tooling now creates its context independently of web authentication configuration.
- Moved role and ownership enforcement to the API. Private files are served through authenticated endpoints by file ID. Public registration creates a Guest account.
- Reworked token refresh and sign-out. The API uses a short-lived access token and an HttpOnly session cookie. TLS is required for deployed use.
- Added request and file-size limits, unique storage names and streamed downloads. Uploads and metadata are managed together by the API.
- Verified fresh and legacy migrations against test MariaDB databases, including login with an existing password hash and download of a legacy file.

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

Back up both the MySQL database and the `FileUploaderServer/Resources/Files` folder before running the initialization command against an existing installation. The baseline uses existing `Users` and `DataFiles` tables when they are present. The next migrations enforce unique usernames and attach file records to known accounts by their original uploader name.

The username migration expects names within 100 characters and unique under the case-insensitive `utf8mb4_unicode_ci` collation. Resolve any conflicts before applying it. Existing password hashes remain usable. Existing sessions require signing in again. File records without a matching account retain their visibility settings and can be managed by an administrator. Keep the legacy directory structure when copying old file contents.

Set `FileStorage__RootPath` if the files are stored elsewhere. The default is `Resources/Files` under the API content root. Use a writable data directory outside any publicly served directory.

## API and limits

- `POST /api/User/login` returns a short-lived bearer token and sets an HttpOnly session cookie. `POST /api/Token/refresh` and `POST /api/Token/revoke` use the cookie and take an empty JSON object.
- `GET /api/File` lists files visible to the current account. `GET /api/File/{id}/content` streams a download. Add `preview=true` for supported audio, video and raster images.
- `POST /api/File` accepts multipart fields `files` and `isPrivate`. Optional `name` and `description` apply to a single file. The limit is **25 MiB per file, 100 MiB total and 10 files per request**.
- The uploader or an administrator can read private files. Uploading requires the User or Administrator role. Self-registration creates a Guest account. Administrators can assign elevated roles.

Use HTTPS outside local development and serve the frontend and API from the same origin where practical. Provide the connection string and signing key through deployment secrets. If a separate frontend origin is needed, configure exact trusted origins under `Cors:AllowedOrigins`. The browser session cookie expects the frontend and API to be same-site.

The project deliberately targets .NET 8 for the local Windows setup. Its Microsoft support ended on November 10, 2026. See the [Microsoft lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core).

## Verification

Run `dotnet build` from the server project directory. With a separate test database, run `dotnet run -- --initialize-database` and use Swagger or a client to verify sign-in, file permissions, upload limits, preview and download. A dedicated automated backend test suite is planned.

## Roadmap

- Review role permissions and user visibility across the API. Give administrators the management access they need and limit ordinary accounts to the profile and role information they are allowed to see.
- Refactor account, file, audit and settings code into focused modules. Reuse filtering, validation and pagination across endpoints. Keep ownership and authorization checks in the API.
- Add an audit log that records who performed an action, what changed and when. Restrict access to the log.
- Add runtime settings for administrators. Support system announcements, blocked file types, and hourly or daily upload-count limits. Enforce upload rules on the server.
- Introduce email addresses at registration with manual account approval first. Keep a separate verification step in the account flow so automated email confirmation can be added later.
- Support account-level profile preferences as needed for shared language, theme and display name across clients. Evaluate any additional profile fields before storing them.
- Keep the API usable by the Angular client and the planned React client. Share the API contract for authentication, filters and files.
- Add automated tests for login and token refresh, roles and ownership, account approval, audit entries, upload rules and quotas, and database migrations.

### Final milestone

After the refactoring, feature work and tests are complete, upgrade the API from .NET 8 to .NET 10. Verify the MySQL provider, migrations and compatibility with both clients.

## Copyright and usage

Copyright (c) 2024–2026 LoginMatthew. All rights reserved.

Fileuploader is a personal project for sharing files on a local network. No license is granted to copy, modify, distribute, or otherwise reuse the project. Public GitHub repositories may still be viewed and forked through GitHub as allowed by GitHub's Terms of Service. Third-party components remain subject to their respective licenses.
