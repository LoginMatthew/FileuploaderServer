# MySQL / SQL Server: start and switch

From the Python repository root, in the VS Code terminal:

```powershell
# Python + MySQL (start XAMPP MySQL first)
.\.venv\Scripts\python.exe scripts\run_backend.py --backend python --provider mysql
# Python + SQL Server
.\.venv\Scripts\python.exe scripts\run_backend.py --backend python --provider sqlserver
# .NET + MySQL
.\.venv\Scripts\python.exe scripts\run_backend.py --backend dotnet --provider mysql
# .NET + SQL Server
.\.venv\Scripts\python.exe scripts\run_backend.py --backend dotnet --provider sqlserver
```

From the .NET repository root, in a Visual Studio or VS Code terminal:

```powershell
.\Tests\start-backend.ps1 -Backend dotnet -Provider mysql
.\Tests\start-backend.ps1 -Backend dotnet -Provider sqlserver
```

Stop the active backend with Ctrl+C before starting the other command. Both use port 5003.
The clients keep their existing proxies. Switching providers selects separate datasets; it never transfers data.
Returning to a provider reuses its previous accounts and files. Sign in again after switching datasets.

## First SQL demo setup

From the Python repository root, under the Windows account used in SSMS:

```powershell
.\.venv\Scripts\python.exe scripts\sqlserver_demo.py initialize
```

This creates only the approved `fileuploader_demo_sqlserver` on `.\SQLEXPRESS`, prompts twice for the
`demo-admin` password (hidden input), applies EF migrations and checks Python compatibility.
Do not initialize Alembic against this EF-owned database. Unknown existing databases are refused.
A completed repeated initialization checks the schema without resetting the administrator password.
Run initialization under the Windows account you use to connect through SSMS.

## Configuration

MySQL uses the existing Python `.env` and .NET appsettings connections. Configure both to the same MySQL
database when sharing data. Launch overrides affect child processes only and replace stale SQL shell overrides.
The launchers do not rewrite configuration files.

SQL demo storage: `FileuploaderServerPython/Resources/SqlServerDemo/Files`.
Local ownership record and shared secret signing key: `FileuploaderServerPython/artifacts/sqlserver-demo/`.
These directories are ignored by Git; keep them private and retain them across runs.
Local Windows authentication uses an encrypted connection with local certificate trust, intended for development.

Prerequisites: sibling backend repositories, built .NET Debug DLL, Python virtual environment with the
`sqlserver` extra, running SQLEXPRESS and Microsoft ODBC Driver 17. Existing application databases are
never used as write-test fixtures by the demo setup.

## Visual Studio F5 profiles

Set FileUploaderServer as the startup project. Choose `MySQL` or `MSSQL (SQLEXPRESS)` beside the green Run
button, then press F5. Switch with Shift+F5, select the other profile, then F5. Reload the project if needed.
MySQL keeps the existing local appsettings/user-secrets connection; SQL uses the named demo and its shared
Python file directory. Initialize the SQL demo separately once. F5 never runs migrations.
Sign in again after switching backends if needed; these profiles do not load the Python demo signing key.
